"""Inspect the actual baked primitives, jump schedule and 48 kHz mono fold-down.

    python tools/stage_view.py
    python tools/stage_view.py --wide --fov 75

This is an offline inspection render, not a recording of the Unity client.
The soundtrack is taken before network encoding and the voice volume controls.
"""

import argparse
import math
import subprocess
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image
from preview_render import (
    HUD_JSON,
    OUT_DIR,
    PCM_PATH,
    STAGE_PATH,
    HudCompositor,
    gl,
    load_stage,
    make_primitive_mesh,
)
from rig import DURATION, HZ, playback_frame


class PrimitiveView:
    def __init__(self, stage, width=1920, height=1080, fov=60):
        self.stage = stage
        self.size = (width, height)
        self.ctx = ctx = gl.create_standalone_context(require=330)
        src = Path(__file__).with_suffix(".glsl").read_text(encoding="utf8")
        prefix = f"#version 330\n#define GROUPS {stage['groups']}\n#define LIGHTS {stage['num_lights']}\n"
        self.prog = ctx.program(vertex_shader=prefix + "#define VERTEX\n" + src, fragment_shader=prefix + src)
        fy = 1 / math.tan(math.radians(0.5 * fov))
        self.prog["lens"].value = (fy * height / width, fy)
        self.meshes = []
        for kind, items in enumerate(stage["bytype"]):
            model = ctx.buffer(make_primitive_mesh(kind).tobytes())
            parts = ctx.buffer(np.float32(items).tobytes())
            vao = ctx.vertex_array(
                self.prog,
                [
                    (model, "3f 3f", "vertex", "normal"),
                    (parts, "16f 3f 4f 1f /i", "part", "size", "tint", "groupId"),
                ],
            )
            self.meshes.append((vao, len(items)))
        self.target = ctx.simple_framebuffer(self.size, components=4, samples=min(4, ctx.max_samples))
        self.flat = ctx.simple_framebuffer(self.size, components=4)
        self.hud = HudCompositor(HUD_JSON, width, height)

    def image(self, key, hud=True):
        self.target.use()
        self.target.clear(0.04, 0.055, 0.071, 1.0, depth=1.0)
        self.ctx.enable_only(gl.DEPTH_TEST | gl.CULL_FACE)
        self.prog["pose"].write(self.stage["motion"][key])
        lamps = self.stage["lights"][key]
        self.prog["location"].write(lamps[:, [0, 1, 2, 6]].tobytes())
        self.prog["energy"].write(lamps[:, [3, 4, 5, 7]].tobytes())
        for vao, n in self.meshes:
            vao.render(instances=n)
        self.ctx.copy_framebuffer(self.flat, self.target)
        image = Image.frombytes("RGB", self.size, self.flat.read(components=3, alignment=1)).transpose(
            Image.Transpose.FLIP_TOP_BOTTOM
        )
        return self.hud.compose(image, key) if hud else image


def wide_lens(stage):
    """Mirror the optional client rig as a single linear map in the plane frame."""
    groups = np.flatnonzero((stage["poses"][40, :, 7] > 0) & (stage["poses"][40, :, 2] < -1))
    body = next(
        int(p[-1]) for p in stage["bytype"][2] if abs(p[14] - 7.186) < 0.001 and abs(p[16] - 1.32) < 0.001
    )
    gain = 1.3290493
    if body not in groups or len(groups) != 6:
        raise ValueError("Missing six-group transport rig")
    for key in range(66):
        world = stage["motion"][key].swapaxes(-1, -2)
        anchor = world[body] @ np.asarray((0.0, -0.22, 8.0, 1.0))
        basis = world[body, :3, :3].astype(float)
        change = np.eye(4)
        change[:3, :3] = basis @ np.diag([gain, gain, 1.0]) @ basis.T
        change[:3, 3] = anchor[:3] - change[:3, :3] @ anchor[:3]
        world[groups] = change @ world[groups]
        if np.linalg.norm(world[body] @ np.asarray((0.0, -0.22, 8.0, 1.0)) - anchor) > 0.0001:
            raise ValueError("Moved radar tip")


def inspect(output, fov, wide=False):
    stage = load_stage(STAGE_PATH)
    if wide:
        wide_lens(stage)
    renderer = PrimitiveView(stage, fov=fov)
    output.parent.mkdir(exist_ok=True, parents=True)
    with tempfile.TemporaryDirectory(dir=output.parent) as directory:
        dest = Path(directory) / output.name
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
            "1920x1080",
            "-r",
            "60",
            "-i",
            "-",
            "-f",
            "s16le",
            "-ar",
            "48000",
            "-ac",
            "1",
            "-i",
            str(PCM_PATH),
            "-map",
            "0:v",
            "-map",
            "1:a",
            "-vf",
            "scale=out_color_matrix=bt709:out_range=tv",
            "-colorspace",
            "bt709",
            "-color_primaries",
            "bt709",
            "-color_trc",
            "bt709",
            "-metadata",
            "title=九尾狐 · 服务端几何检查 · 离线模拟",
            "-c:v",
            "libx264",
            "-crf",
            "16",
            "-preset",
            "fast",
            "-pix_fmt",
            "yuv420p",
            "-c:a",
            "aac",
            "-b:a",
            "160k",
            "-movflags",
            "+faststart",
            str(dest),
        ]
        with subprocess.Popen(args, stdin=subprocess.PIPE) as proc:
            last = -1
            try:
                for i in range(round(60 * DURATION)):
                    key = int(playback_frame(i * HZ / 60) + 0.000001)
                    if key != last:
                        last = key
                        body = renderer.image(key).tobytes()
                    proc.stdin.write(body)
            finally:
                proc.stdin.close()
            if proc.wait():
                raise RuntimeError("Primitive view could not be encoded")
        dest.replace(output)
    print(f"Saved {output.name}: {fov} degrees, {HZ} Hz, 48 kHz mono")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fov", type=float, default=60)
    parser.add_argument("--wide", action="store_true", help="match .ntf lens wide")
    parser.add_argument("--output", type=Path)
    options = parser.parse_args()
    if not 30 <= options.fov <= 110:
        parser.error("Use a vertical field of view between 30 and 110 degrees")
    filename = "NtfDrop_Wide.mp4" if options.wide else "NtfDrop_Stage.mp4"
    inspect(options.output or OUT_DIR / filename, options.fov, options.wide)
