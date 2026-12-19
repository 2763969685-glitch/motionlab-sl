"""Build a local shot-analysis viewer from a reference edit and the finished render.

Only the opening aircraft stills and measured curves are inlined. The optional
side-by-side playback reads the two existing local videos in a web browser.
"""

import argparse
import base64
import io
import json
import os
import subprocess
from pathlib import Path
from urllib.parse import quote

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
KEYS = [
    (27, "交叉"),
    (57, "远景"),
    (60, "跳切"),
    (66, "定焦"),
    (120, "蓄势"),
    (123, "再切"),
    (136, "近景"),
    (150, "冲近"),
    (162, "逼近"),
    (165, "压低"),
    (171, "贴脸"),
    (174, "回弹"),
    (175, "追近"),
    (179, "突进"),
    (182, "轻退"),
    (186, "贴镜"),
    (188, "封镜"),
    (189, "切黑"),
]


def probe(path):
    raw = subprocess.check_output(
        [
            "ffmpeg",
            "-nostdin",
            "-v",
            "error",
            "-i",
            str(path),
            "-an",
            "-vf",
            "fps=60,scale=512:288:flags=lanczos",
            "-frames:v",
            "190",
            "-pix_fmt",
            "rgb24",
            "-f",
            "rawvideo",
            "-",
        ]
    )
    rgb = np.frombuffer(raw, np.uint8).reshape(190, 288, 512, 3)
    y = rgb @ np.asarray([0.2126, 0.7152, 0.0722], "f4")
    mask = np.ones((288, 512), dtype=bool)
    mask[:61, :94] = False
    mask[:38, 415:] = False
    mask[230:, :113] = False
    counts = (y[:, mask] < 140).sum(axis=1)
    values = np.round(100 * counts / mask.sum(), 3)
    stills = []
    for key, name in KEYS:
        b = io.BytesIO()
        Image.fromarray(rgb[key]).save(b, format="JPEG", quality=88, optimize=True)
        stills.append("data:image/jpeg;base64," + base64.b64encode(b.getvalue()).decode("ascii"))
    return {"coverage": values.tolist(), "stills": stills}


def build(reference, render, report):
    report.parent.mkdir(exist_ok=True, parents=True)

    def url(file):
        return quote(
            os.path.relpath(file.resolve(), report.resolve().parent).replace(chr(92), "/"), safe="/.-_"
        )

    video = [url(reference), url(render)]
    alternatives = {
        "NtfDrop_Cinema_4K.mp4": "电影版 · 4K",
        "NtfDrop_Preview.mp4": "完整版 · 1080p",
        "NtfDrop_Stage.mp4": "模型 · 标准 60°",
        "NtfDrop_Wide.mp4": "模型 · 宽视场 75°",
    }
    editions = [[alternatives.get(render.name, "SL 预演"), url(render)]]
    for filename, title in alternatives.items():
        candidate = render.with_name(filename)
        if candidate.resolve() != render.resolve() and candidate.is_file():
            editions.append([title, url(candidate)])
    shots = [probe(f) for f in (reference, render)]
    page = Path(__file__).with_name("review.html").read_text(encoding="utf-8")
    data = json.dumps(
        {"keys": KEYS, "shots": shots, "files": video, "editions": editions},
        ensure_ascii=False,
        separators=(",", ":"),
    )
    report.write_text(page.replace("/* SHOT_DATA */null", data), encoding="utf-8")
    print(report, report.stat().st_size, "bytes")
    # Re-read the actual output before accepting it. Values for a key must come
    # from the very same 190-frame run used for the plot, including the blackout.
    encoded = report.read_text(encoding="utf-8").split("const footage=", 1)[1].split(";\n", 1)[0]
    stored = json.loads(encoded)
    for item, expected in zip(stored["shots"], shots):
        assert len(item["stills"]) == len(KEYS)
        for s in item["stills"]:
            im = Image.open(io.BytesIO(base64.b64decode(s.split(",")[1])))
            assert im.size == (512, 288)
            im.verify()
        assert item["coverage"] == expected["coverage"]
        assert len(item["coverage"]) == 190 and item["coverage"][189] > 99.0
    # The final 18 exposures include two 60 Hz kickbacks. Compare their
    # actual per-frame values, never a single score for the entire edit.
    delta = np.abs(np.subtract(*[a["coverage"][171:189] for a in stored["shots"]]))
    if delta.size != 18 or not np.isfinite(delta).all():
        raise ValueError("Missing close approach frames")
    print(
        f"Final 18 exposures: dark area mean absolute difference {delta.mean():.3f} pp, maximum {delta.max():.3f} pp"
    )
    for frame, name in KEYS:
        print(f"{name} {frame / 60:.3f}s", *(f"{v['coverage'][frame]:.2f}%" for v in stored["shots"]))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reference", type=Path)
    parser.add_argument("--render", type=Path, default=ROOT / "preview" / "NtfDrop_Preview.mp4")
    parser.add_argument("--output", type=Path, default=ROOT / "preview" / "NtfDrop_Compare.html")
    args = parser.parse_args()
    build(args.reference, args.render, args.output)
