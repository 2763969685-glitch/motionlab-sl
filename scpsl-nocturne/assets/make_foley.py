"""Build or verify the two original goggle sounds. Requires numpy, scipy and FFmpeg with libopus.

    python make_foley.py             # rebuild both raw streams and decoded WAV previews
    python make_foley.py --verify    # check raw streams and previews without rewriting them
"""
import argparse
import json
import struct
import subprocess
from pathlib import Path

import numpy as np
from scipy import signal
from scipy.io import wavfile

OUT = Path(__file__).resolve().parent
RATE, FRAME, SIZE = 48000, 480, 20
CLIPS = {"on": 118, "off": 114}
TAU = 2 * np.pi


def rms(x):
    return np.sqrt(np.mean(x**2))


def synth(on, frames):
    rng = np.random.default_rng(817 if on else 818)
    out = np.zeros(frames * FRAME)

    def times(length):
        return np.arange(round(length * RATE)) / RATE

    def add(start, x):
        i = round(start * RATE)
        out[i:i + len(x)] += x[:len(out) - i]

    def noise(t, low, high):
        sos = signal.butter(2, (low, high), btype="bandpass", fs=RATE, output="sos")
        x = signal.sosfilt(sos, rng.standard_normal(len(t)))
        return x / rms(x)

    def swipe(start, duration, level):
        # Muted cloth, leather against ridged plastic, and short irregular scrapes.
        t = times(duration)
        env = np.sin(np.pi * t / duration)**1.6
        samples = np.arange(0, duration, .009)
        pressure = np.interp(t, samples, rng.uniform(.32, 1.2, len(samples)))
        add(start, level * env * pressure * (noise(t, 120, 510) + .45 * noise(t, 650, 1770)
                                            + .2 * noise(t, 2850, 8300)))
        for when in rng.uniform(0, duration, int(220 * duration)):
            u = times(.014)
            scratch = noise(u, 1800, 7600) * np.exp(-u / .0028)
            add(start + when, .32 * level * np.sin(np.pi * when / duration) * scratch)

    def impact(start, level, pitch=1., hardness=1.):
        # One grip assembly. Its body, bracket and small spring ring for different times.
        t = times(.185)
        y = np.zeros_like(t)
        for freq, gain, decay in [(162, .76, .025), (296, .44, .018), (544, .4, .012),
                                  (979, .26, .008), (1676, .23, .012), (2931, .13, .018),
                                  (4876, .085, .01)]:
            f = freq * pitch * rng.uniform(.96, 1.04)
            phase = TAU * f * (t + .00018 * (1 - np.exp(-t / .003))) + rng.uniform(-1, 1)
            y += gain * (hardness if freq > 600 else 1.) * np.sin(phase) * np.exp(-t / decay)
        y += .52 * noise(t, 450, 2350) * np.exp(-t / .006)
        y += .72 * hardness * noise(t, 3050, 10200) * np.exp(-t / .0024)
        add(start, level * y * (1 - np.exp(-t / .00019)))

    def hinge(start, duration):
        t = times(duration)
        r = t / duration
        env = np.sin(np.pi * r)**.85
        friction = noise(t, 230, 890) + .4 * noise(t, 1170, 3530)
        bend = 560 + 470 * env + 55 * noise(t, 18, 68)
        strain = np.sin(TAU * np.cumsum(bend) / RATE)
        add(start, env * (.032 * friction + .014 * strain))
        # Uneven bearing chatter, faster around the middle of the turn.
        for a in np.linspace(.025, .984, 17):
            r = np.arccos(1 - 2 * a) / np.pi
            impact(start + r * duration + rng.uniform(-.004, .004),
                   rng.uniform(.014, .049), rng.uniform(.82, 1.28), .35)

    def tube():
        t = times(.75 if on else .32)
        if on:
            freq = 2150 - 1330 * np.exp(-t / .043) + 56 * np.exp(-((t - .165) / .072)**2)
            env = (1 - np.exp(-t / .016)) * np.exp(-t / .38)
            env *= .5 + .5 * np.cos(np.pi * np.clip((t - .35) / .35, 0, 1))
        else:
            freq = 505 + 1645 * np.exp(-np.maximum(t - .05, 0) / .071)
            env = (1 - np.exp(-t / .009)) * np.exp(-np.maximum(t - .08, 0) / .053)
        phase = TAU * np.cumsum(freq + 21 * noise(t, 15, 140)) / RATE
        buzz = np.sin(phase + .24 * np.sin(TAU * 97 * t)) + .18 * np.sin(2.008 * phase)
        buzz += .48 * np.sin(phase * .503) + .44 * np.sin(.142 * phase)
        buzz += .33 * np.sin(TAU * 3610 * t + .85 * np.sin(TAU * 111 * t))
        buzz *= 1 + .18 * noise(t, 30, 270)
        hiss = .35 * noise(t, 680, 3600) + .27 * noise(t, 3200, 8150)
        add(.824 if on else .01, env * (.034 * buzz + .054 * hiss))

    if on:
        swipe(.001, .199, .063)
        impact(.074, .115, .72, .22)
        impact(.153, .175, 1.08, .76)
        impact(.167, .109, 1.25, .86)
        hinge(.229, .497)
        swipe(.30, .352, .052)
        swipe(.581, .189, .051)
        impact(.707, .145, 1.1, .67)
        impact(.747, .53, .86, .88)
        impact(.767, .267, 1.25, 1.48)
        impact(.798, .138, .73, .38)
        impact(.829, .125, 1.64, 1.13)
        swipe(.803, .206, .023)
    else:
        swipe(.019, .186, .039)
        impact(.057, .103, 1.67, .78)
        impact(.178, .283, 1.29, 1.05)
        impact(.201, .176, 1., .68)
        swipe(.201, .268, .057)
        hinge(.323, .548)
        swipe(.521, .418, .053)
        impact(.851, .105, .69, .53)
        impact(.886, .452, .85, .82)
        impact(.927, .355, 1.11, 1.31)
        impact(.938, .137, 1.39, .55)
        swipe(.921, .202, .041)
        impact(1.037, .051, .65, .16)
    tube()
    # Short reflections inside the helmet. Keep the direct transients dominant.
    dry = out.copy()
    for delay, gain in ((.0037, -.119), (.0071, .086), (.0118, .053), (.0215, -.043)):
        add(delay, gain * dry)
    y = signal.sosfilt(signal.butter(2, [68, 10600], btype="bandpass", fs=RATE, output="sos"), out)
    y = np.tanh(1.52 * y)
    y[-2400:] *= np.linspace(1., 0., 2400)**2
    return .59 * y / np.max(np.abs(y))


def ffmpeg(args, data):
    return subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-xerror", *args.split()],
                          input=data, stdout=subprocess.PIPE, check=True).stdout


def encode(x):
    # Each new process starts a fresh encoder. Low-delay CELT adds 120 samples.
    return ffmpeg("-f f32le -ar 48000 -ac 1 -i pipe:0 -map 0:a -c:a libopus -application lowdelay "
                  f"-b:a {SIZE*800} -vbr off -compression_level 10 -frame_duration 10 -f data pipe:1",
                  x[:-120].astype("<f4").tobytes())


def page(seq, flags, granule, packets):
    # Temporary Ogg framing only for the independent decode. All segments < 255 bytes.
    buf = bytearray(struct.pack("<4sBBQIIIB", b"OggS", 0, flags, granule, 1, seq, 0, len(packets)))
    buf.extend(map(len, packets))
    buf.extend(b"".join(packets))
    crc = 0
    for byte in buf:
        crc ^= byte << 24
        for _ in range(8):
            crc = ((crc << 1) ^ (0x04C11DB7 if crc >> 31 else 0)) & 0xffffffff
    struct.pack_into("<I", buf, 22, crc)
    return buf


def decode(raw, count):
    assert len(raw) == count * SIZE
    packets = [raw[i:i + SIZE] for i in range(0, len(raw), SIZE)]
    # CELT, one 10 ms mono frame, any bandwidth. No Ogg headers in the game assets.
    assert all(p[0] >> 3 in (18, 22, 26, 30) and p[0] & 7 == 0 for p in packets)
    head = struct.pack("<8sBBHIhB", b"OpusHead", 1, 1, 0, RATE, 0, 0)
    ogg = page(0, 2, 0, [head]) + page(1, 0, 0, [b"OpusTags" + bytes(8)])
    ogg += page(2, 4, count * FRAME, packets)
    pcm = ffmpeg("-c:a libopus -f ogg -i pipe:0 -f f32le pipe:1", ogg)
    decoded = np.frombuffer(pcm, dtype="<f4").astype(float)
    assert len(decoded) == count * FRAME and np.isfinite(decoded).all()
    assert .1 < np.max(np.abs(decoded)) < .9 and rms(decoded[-960:]) < .002
    return decoded


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--verify", action="store_true")
    verify = parser.parse_args().verify
    summary = {}
    for name, frames in CLIPS.items():
        path = OUT / (name + ".bin")
        preview = path.with_suffix(".wav")
        if not verify:
            path.write_bytes(encode(synth(name == "on", frames)))
        raw = path.read_bytes()
        x = decode(raw, frames)
        pcm = np.rint(x * 32767).astype("<i2")
        if verify:
            sr, stored = wavfile.read(preview)
            assert sr == RATE and np.array_equal(pcm, stored)
        else:
            wavfile.write(preview, RATE, pcm)
        summary[name] = dict(frames=frames, bytes=len(raw), packet_bytes=SIZE, channels=1,
                             rate=RATE, bps=round(len(raw)*8*RATE/len(x)), decoded_samples=len(x),
                             peak_dBFS=round(float(20*np.log10(np.max(np.abs(x)))), 2),
                             rms_dBFS=round(float(20*np.log10(rms(x))), 2))
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
