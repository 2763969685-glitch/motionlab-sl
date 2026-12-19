"""Prepare the viewer-supplied edit for stereo previews and the mono SL transmitter.

Import the local video once using --import-video. Rebuilds use only the trimmed
stereo master. There is no extra dialogue or music and no platform bumper.
"""

import subprocess
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path

import numpy as np
from rig import RATE, SAMPLES, compact_mix
from scipy.io import wavfile

ROOT = Path(__file__).resolve().parents[1]
MASTER = ROOT / "assets" / "NtfDrop_Source.wav"


def import_video(path):
    raw = subprocess.check_output(
        [
            "ffmpeg",
            "-nostdin",
            "-v",
            "error",
            "-i",
            str(path),
            "-map",
            "0:a:0",
            "-vn",
            "-ac",
            "2",
            "-ar",
            str(RATE),
            "-f",
            "f32le",
            "-",
        ]
    )
    x = np.frombuffer(raw, dtype="<f4").reshape(-1, 2)[:SAMPLES]
    if len(x) != SAMPLES or not np.isfinite(x).all():
        raise ValueError("Source audio is too short or invalid")
    # AAC can decode over unity. One constant gain keeps stereo phase and dynamics intact.
    gain = min(1.0, 0.86 / float(np.max(np.abs(x))))
    master = x * gain
    # The platform sting is after the cut. Ease out the last, already quiet, 54 ms.
    end = round(0.054 * RATE)
    master[-end:] *= np.cos(np.linspace(0, np.pi / 2, end))[:, None] ** 2
    wavfile.write(MASTER, RATE, np.rint(master * 32767).astype("<i2"))
    print(f"Imported {path.name}, gain {gain:.8f} / {20 * np.log10(gain):.3f} dB")


def bake():
    rate, wave = wavfile.read(MASTER)
    if rate != RATE or wave.shape != (SAMPLES, 2) or wave.dtype != np.int16:
        raise ValueError("Expected a 22.05 s 48 kHz PCM16 stereo master")
    mono = np.rint(wave.mean(axis=1)).astype("<i2")
    if not np.any(mono) or np.abs(mono[-1]) > 1:
        raise ValueError("Silent or untrimmed audio")
    (ROOT / "assets" / "NtfDrop.pcm").write_bytes(mono.tobytes())
    print("Stereo master SHA-256", sha256(MASTER.read_bytes()).hexdigest())
    for label, samples in (("stereo", wave), ("SL", mono), ("compact SL", compact_mix(mono))):
        s = samples.astype(float) / 32768
        print(
            f"{label:12} {len(s):7} samples, {len(s) / RATE:.5f}s, peak {20 * np.log10(abs(s).max()):+.2f} dBFS, RMS {10 * np.log10(np.mean(s * s)):+.2f} dBFS"
        )


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--import-video", type=Path)
    args = parser.parse_args()
    if args.import_video:
        import_video(args.import_video)
    bake()
