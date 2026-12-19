"""Optional offline codec regression check. Run after baking NtfDrop.pcm.

    python tools/check_ntf_opus.py
    python tools/check_ntf_opus.py --headroom 0.95   # compare a different ceiling

Uses ffmpeg with libopus. This exercises a range of encoder configurations,
not the game's network path or a particular client's speaker settings.
"""

import argparse
import subprocess
from concurrent.futures import ThreadPoolExecutor
from itertools import product
from pathlib import Path

import numpy as np
from rig import SAMPLES, SKIP_SAMPLES, compact_mix


def ffmpeg(args, data):
    return subprocess.run(
        ["ffmpeg", "-nostdin", "-loglevel", "error", *args], input=data, stdout=subprocess.PIPE, check=True
    ).stdout


def round_trip(source, case):
    mode, frame, bitrate, start = case
    encoded = ffmpeg(
        [
            "-f",
            "f32le",
            "-ar",
            "48000",
            "-ac",
            "1",
            "-i",
            "-",
            "-c:a",
            "libopus",
            "-application",
            mode,
            "-frame_duration",
            str(frame),
            "-b:a",
            f"{bitrate}k",
            "-f",
            "ogg",
            "-",
        ],
        (compact_mix(source) if start else source).tobytes(),
    )
    decoded = ffmpeg(["-i", "-", "-ac", "1", "-ar", "48000", "-f", "f32le", "-"], encoded)
    samples = np.frombuffer(decoded, dtype="<f4")
    if len(samples) != len(source) - start or not np.isfinite(samples).all():
        raise ValueError(f"Invalid decode for {case}")
    peak = np.max(np.abs(samples))
    return float(peak), case, np.count_nonzero(np.abs(samples) >= 1)


def check(headroom):
    path = Path(__file__).resolve().parents[1] / "assets" / "NtfDrop.pcm"
    x = np.fromfile(path, dtype="<i2").astype("<f4") / np.float32(32768)
    if len(x) != SAMPLES or np.max(abs(x)) == 0:
        raise ValueError("Bake the 22.05 second mono PCM first")
    # Mirror EntrySound.Enable's float32 gain, then the transmitter's pre-encode boost.
    scale = np.float32(headroom) / max(np.float32(1), np.max(abs(x)) * np.float32(1.414214))
    source = x * scale * np.float32(np.sqrt(2))
    cases = product(("voip", "audio"), (10, 20), (16, 24, 32, 48, 64), (0, SKIP_SAMPLES))
    with ThreadPoolExecutor(max_workers=4) as pool:
        results = list(pool.map(lambda case: round_trip(source, case), cases))
    for peak, (mode, frame, bitrate, start), count in results:
        print(f"{mode:5} {frame}ms {bitrate:2}kbps skipped={start:6} peak={peak:.6f} over={count}")
    print(f"{len(results)} cases, ceiling {headroom:.3f}, highest decoded peak {max(results)[0]:.6f}")
    if any(peak == 0 or count for peak, _, count in results):
        raise SystemExit("Opus decode was silent or exceeded headroom")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--headroom", type=float, default=0.64)
    check(parser.parse_args().headroom)
