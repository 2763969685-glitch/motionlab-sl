"""Build a timed Opus resource for Chime without a server-side codec dependency.

    python pack_sound.py mix.wav chime.bin
    python pack_sound.py chime.bin 3.0=bell.wav 14=impact.wav

For overlapping cues, mix them beforehand and use the first form.
"""
import array
import math
import struct
import subprocess
import sys
from pathlib import Path

RATE = 48000
SAMPLES = 1920  # 40 ms mono
LIMIT = 16 * RATE
PACKET = 80     # bytes per frame at 16 kbit/s CBR


def ffmpeg(args, pcm=None):
    return subprocess.run(
        ["ffmpeg", "-nostdin", "-v", "error", *args, "pipe:1"],
        input=pcm, stdout=subprocess.PIPE, check=True
    ).stdout


def encode(cues):
    pcm = bytearray()
    for start, path in sorted(cues):
        if not 0 <= start < LIMIT / RATE:
            raise ValueError("Each start time must be in [0, 16) seconds")
        at = round(start * RATE) * 2
        if at < len(pcm):
            raise ValueError(f"Overlapping cue at {start:g}s. Mix overlapping audio first.")
        part = ffmpeg(["-i", str(path), "-map", "0:a:0", "-t", "17", "-ac", "1",
                       "-ar", str(RATE), "-f", "s16le"])
        if not part or at + len(part) > 2 * LIMIT:
            raise ValueError(f"{path} is empty or extends beyond the 16s show")
        pcm.extend(bytes(at - len(pcm)))
        pcm.extend(part)
    # The raw data muxer emits consecutive libopus payloads without Ogg headers.
    data = ffmpeg(["-f", "s16le", "-ar", str(RATE), "-ac", "1", "-i", "pipe:0",
                   "-map", "0:a:0", "-c:a", "libopus", "-b:a", "16000", "-vbr", "off",
                   "-frame_duration", "40", "-f", "data"], pcm)
    frames = math.ceil(len(pcm) / (SAMPLES * 2))
    if len(data) not in (frames * PACKET, (frames + 1) * PACKET):
        raise ValueError("Unexpected Opus packet count. Use FFmpeg with libopus CBR.")
    used = set()
    samples = array.array("h", pcm)
    if sys.byteorder != "little":
        samples.byteswap()
    for index in range(frames):
        chunk = samples[index * SAMPLES:(index + 1) * SAMPLES]
        if max(chunk) >= 8 or min(chunk) <= -8:
            # Include one frame of codec preroll and tail around active sound.
            used.update(range(index - 1, index + 2))
    output = bytearray(b"MA40")
    for index in sorted(used):
        if 0 <= index < min(LIMIT // SAMPLES, len(data) // PACKET):
            output.extend(struct.pack("<H", index))
            output.extend(data[index * PACKET:(index + 1) * PACKET])
    if len(output) == 4:
        raise ValueError("No audible samples")
    return output


if __name__ == "__main__":
    if len(sys.argv) < 3:
        raise SystemExit(__doc__)
    if "=" in sys.argv[2]:
        output = Path(sys.argv[1])
        cues = [(float(t), Path(p)) for t, p in (arg.split("=", 1) for arg in sys.argv[2:])]
    else:
        if len(sys.argv) != 3:
            raise SystemExit(__doc__)
        output = Path(sys.argv[2])
        cues = [(0, Path(sys.argv[1]))]
    if output.resolve() in {p.resolve() for _, p in cues}:
        raise ValueError("Output must differ from the source")
    resource = encode(cues)
    output.write_bytes(resource)
    count = (len(resource) - 4) // (PACKET + 2)
    print(f"{output}: {count} Opus messages, {count * 0.04:.2f}s active, "
          f"{count * PACKET} payload bytes")
