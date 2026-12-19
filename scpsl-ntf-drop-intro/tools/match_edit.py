"""Offline A/B check of a local edit, its SL render, and the submitted soundtrack.

The comparison keeps the reference video external. Only timing data and the
measured keyframe landmarks are exported. No game textures or models are read.
"""

import argparse
import json
import subprocess
from pathlib import Path

import numpy as np
from rig import DURATION, RATE, SAMPLES
from scipy.signal import correlate

ROOT = Path(__file__).resolve().parents[1]
CHANGES = (60, 123, 189)
# Time in 1/60 s increments. Both clips are converted by presentation timestamp,
# since the source changes frame cadence over its end card.
LABELS = [
    (19, "护航交叉"),
    (54, "远机显影"),
    (60, "第一次跳切"),
    (66, "定焦"),
    (120, "压住"),
    (123, "第二次跳切"),
    (141, "机身逼近"),
    (171, "最后突进"),
    (180, "再近一档"),
    (188, "贴镜"),
    (189, "切黑"),
    (216, "暗舱"),
    (341, "尾门"),
    (498, "反打"),
    (757, "俯拍"),
    (813, "绿灯"),
    (948, "队员名牌"),
    (1072, "急退"),
    (1092, "白场"),
    (1141, "右侧伴飞"),
    (1163, "左侧伴飞"),
    (1233, "飞抵站点"),
    (1302, "交还视角"),
]


def decode(file, extra):
    return subprocess.check_output(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(file), *extra, "-"])


def audio(file):
    return np.frombuffer(
        decode(file, ["-vn", "-ac", "2", "-ar", str(RATE), "-t", str(DURATION), "-f", "f32le"]), "<f4"
    ).reshape(-1, 2)


def luma(file):
    return np.frombuffer(
        decode(
            file,
            [
                "-an",
                "-vf",
                "fps=60,scale=256:144:flags=area",
                "-t",
                str(DURATION),
                "-pix_fmt",
                "gray",
                "-f",
                "rawvideo",
            ],
        ),
        "u1",
    ).reshape(-1, 144, 256)


def detect(frames):
    # Omit both corners with channel marks, skip affordances or nameplates.
    active = frames[:, 26:115, 20:236].astype("f4")
    hits = []
    for idx in CHANGES:
        # The first frames of each exposure pulse are intentionally veiled.
        # Use absolute changes on the projected wing line in the camera gate.
        if idx == 189:
            black = np.flatnonzero(active[180:206].mean(axis=(1, 2)) < 8.0)
            hits.append(int(180 + black[0]) if len(black) else None)
            continue
        box = active[:140, 30:63, :]
        shift = np.mean(np.abs(np.diff(box, axis=0)), axis=(1, 2))
        lo = idx - 4
        key = lo + int(np.argmax(shift[lo - 1 : idx + 2]))
        hits.append(key)
    return hits


def sync(a, b):
    if len(a) < SAMPLES or len(b) < SAMPLES:
        raise ValueError("Short reference or render")
    a = a[:SAMPLES].astype("f8")
    b = b[:SAMPLES].astype("f8")
    channels = [float(np.corrcoef(x, y)[0, 1]) for x, y in zip(a.T, b.T)]
    offsets = []
    for start in range(0, 21, 2):
        left = RATE * start + 4800
        right = left + round(1.75 * RATE)
        pad = 2400
        original = a[left:right].mean(axis=1)
        test = b[left - pad : right + pad].mean(axis=1)
        scores = correlate(test, original, mode="valid", method="fft")
        offset = int(np.argmax(scores)) - pad
        offsets.append(offset)
    return channels, offsets


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reference", type=Path)
    parser.add_argument("--render", type=Path, default=ROOT / "preview" / "NtfDrop_Preview.mp4")
    parser.add_argument("--report", type=Path, default=ROOT / "obj" / "edit-match.json")
    args = parser.parse_args()
    channels, offsets = sync(audio(args.reference), audio(args.render))
    print("Stereo Pearson", channels, "Window offsets in samples", offsets)
    if min(channels) < 0.995 or max(map(abs, offsets)) > 2:
        raise ValueError("Check mux timing and source selection")
    a, b = (luma(f) for f in (args.reference, args.render))
    if a.shape != b.shape or len(a) != round(DURATION * 60):
        raise ValueError("Expected full-length footage")
    detections = [detect(a), detect(b)]
    print("Reference and render cut frames", detections)
    if detections != [list(CHANGES), list(CHANGES)]:
        raise ValueError("Source and render cuts differ")
    report = {
        "reference": args.reference.name,
        "render": args.render.name,
        "seconds": DURATION,
        "stereoCorrelation": channels,
        "windowOffsets": offsets,
        "detect": detections,
        "cues": LABELS,
    }
    args.report.parent.mkdir(exist_ok=True, parents=True)
    args.report.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")


if __name__ == "__main__":
    main()
