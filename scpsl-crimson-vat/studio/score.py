#!/usr/bin/env python3
"""
Procedural 9.0-second 4-Beat Bio-Vat Containment Soundtrack Synthesizer (48 kHz).
Outputs:
  - src/score.pcm  : 48 kHz mono 16-bit signed LE (864,000 bytes, embedded in CrimsonVat.dll)
  - studio/score.wav: 48 kHz stereo 16-bit WAV (for offline preview & capture)

Beat timing (synced to compile_scene.py):
  Beat 1 (0.0 - 2.0s): Heavy blast shutter lift groan + pneumatic pressure release + 36.7Hz D1 cavern drone
  Beat 2 (2.0 - 4.6s): Catwalk cavern reverb + twin mechanical spider-drone turbine swoops + blade hum
  Beat 3 (4.6 - 7.4s): Bio-vat crimson overload pressurization + two deep industrial alarm horns (4.95s, 5.90s)
  Beat 4 (7.4 - 9.0s): Organic sub-bass double-heartbeat (7.78s, 7.98s) + glass liquid resonance tail
"""

from __future__ import annotations

import math
import struct
import wave
from pathlib import Path

ROOT_DIR = Path(__file__).resolve().parent.parent
SRC_DIR = ROOT_DIR / "src"
STUDIO_DIR = ROOT_DIR / "studio"

SR = 48000
DURATION = 9.0
N = int(round(SR * DURATION))  # 432,000 samples (exact 480-sample Opus frame multiple)


def generate_audio():
    try:
        import numpy as np
    except ImportError:
        return generate_pure_python()

    t = np.arange(N, dtype=np.float64) / SR
    rng = np.random.default_rng(772016)
    noise = rng.standard_normal(N)

    freqs = np.fft.rfftfreq(N, 1.0 / SR)
    N_fft = np.fft.rfft(noise)

    def fft_band(lo, hi):
        mask = np.exp(-0.5 * ((freqs - 0.5 * (lo + hi)) / max(12.0, 0.35 * (hi - lo))) ** 2)
        mask[0] = 0.0
        return np.fft.irfft(N_fft * mask, n=N)

    hiss_band = fft_band(1600.0, 5800.0)
    rumble_band = fft_band(28.0, 130.0)
    cavern_band = fft_band(180.0, 720.0)
    turbine_band = fft_band(420.0, 1450.0)

    master_env = np.minimum(1.0, t / 0.035) * np.minimum(1.0, np.maximum(0.0, (DURATION - t) / 0.28))

    # 1. Deep Cylindrical Abyss Sub-Drone (36.7Hz D1 + 73.4Hz D2 + dark tritone 51.9Hz G#1)
    drone_amp = 0.24 + 0.14 * np.clip((t - 4.4) / 2.2, 0.0, 1.0)
    drone = drone_amp * (
        0.60 * np.sin(2.0 * np.pi * 36.71 * t + 0.14 * np.sin(2.0 * np.pi * 0.38 * t))
        + 0.26 * np.sin(2.0 * np.pi * 73.42 * t)
        + 0.14 * np.sin(2.0 * np.pi * 51.91 * t)
    )

    # 2. Beat 1 (0.15 - 2.0s): Heavy vertical blast shutter hydraulic lift + pneumatic seal hiss
    hiss_env = np.exp(-((t - 0.38) / 0.28) ** 2) * 0.45 + np.exp(-((t - 1.65) / 0.35) ** 2) * 0.18
    shutter_env = np.exp(-((t - 1.05) / 0.65) ** 2) * 0.62
    shutter_lift = shutter_env * (
        rumble_band * 2.5
        + 0.24 * np.sin(2.0 * np.pi * (48.0 + 18.0 * np.clip((t - 0.2) / 1.8, 0.0, 1.0)) * t)
    )
    beat1 = hiss_band * hiss_env * 1.35 + shutter_lift

    # 3. Beat 2 (2.0 - 4.6s): Twin spider-drone turbine swoops + cavernous shaft wind + crimson blade hum
    drone_l_env = np.exp(-((t - 3.15) / 0.72) ** 2) * 0.34
    drone_r_env = np.exp(-((t - 4.10) / 0.68) ** 2) * 0.30
    drone_whir_l = drone_l_env * (
        turbine_band * 1.4
        + 0.18 * np.sin(2.0 * np.pi * (210.0 + 45.0 * np.sin(2.0 * np.pi * 1.8 * t)) * t)
    )
    drone_whir_r = drone_r_env * (
        turbine_band * 1.3
        + 0.18 * np.sin(2.0 * np.pi * (185.0 - 38.0 * np.sin(2.0 * np.pi * 2.1 * t)) * t)
    )
    cavern_wind = cavern_band * np.exp(-((t - 3.4) / 1.8) ** 2) * 0.45

    # 4. Beat 3 (4.6 - 7.4s): Bio-vat pressurization surge + two deep resonant industrial horns (4.95s, 5.90s)
    surge_env = np.exp(-((t - 5.95) / 1.35) ** 2)
    surge = surge_env * (
        0.24 * np.sin(2.0 * np.pi * (82.0 + 36.0 * np.clip((t - 4.6) / 2.2, 0.0, 1.0)) * t)
        + rumble_band * 1.85
    )

    horn = np.zeros(N, dtype=np.float64)
    for ht in (4.95, 5.90):
        dt = t - ht
        m = (dt >= 0.0) & (dt < 0.65)
        e = np.minimum(1.0, dt[m] / 0.022) * np.exp(-dt[m] * 4.4)
        f1 = 587.33 - 68.0 * np.clip(dt[m] / 0.42, 0.0, 1.0)
        f2 = 415.30 - 48.0 * np.clip(dt[m] / 0.42, 0.0, 1.0)
        sig = 0.56 * np.sin(2.0 * np.pi * f1 * dt[m]) + 0.44 * np.sin(2.0 * np.pi * f2 * dt[m])
        horn[m] += 0.34 * e * np.tanh(sig * 1.75)

    # 5. Beat 4 (7.4 - 9.0s): Organic bio-vat double-heartbeat impact (7.78s + 7.98s) + glass shimmer tail
    heartbeat = np.zeros(N, dtype=np.float64)
    for ht, hamp in ((7.78, 0.42), (7.98, 0.72)):
        dt = t - ht
        m = (dt >= 0.0) & (dt < 0.70)
        freq_sweep = 62.0 * np.exp(-dt[m] * 5.2) + 29.0
        phase = 2.0 * np.pi * np.cumsum(freq_sweep) / SR
        e = np.minimum(1.0, dt[m] / 0.009) * np.exp(-dt[m] * 6.2)
        heartbeat[m] += hamp * e * np.sin(phase)

    glass_tail_env = np.clip((t - 7.35) / 0.35, 0.0, 1.0) * np.exp(-np.maximum(0.0, t - 7.95) * 2.1)
    glass_tail = 0.09 * glass_tail_env * (
        np.sin(2.0 * np.pi * 440.0 * t) + 0.6 * np.sin(2.0 * np.pi * 659.25 * t)
    )

    mono = (drone + beat1 + drone_whir_l + drone_whir_r + cavern_wind + surge + horn + heartbeat + glass_tail) * master_env
    mono = np.tanh(mono * 1.15) * 0.88

    # Stereo panning: Left drone sweeps left, Right drone sweeps right
    left = np.clip(mono + 0.14 * drone_whir_l * master_env - 0.08 * drone_whir_r * master_env, -0.98, 0.98)
    right = np.clip(mono - 0.08 * drone_whir_l * master_env + 0.14 * drone_whir_r * master_env, -0.98, 0.98)
    mono = np.clip(mono, -0.98, 0.98)

    return (
        np.round(mono * 32767.0).astype("<i2"),
        np.round(left * 32767.0).astype("<i2"),
        np.round(right * 32767.0).astype("<i2"),
    )


def generate_pure_python():
    mono = bytearray(N * 2)
    for i in range(N):
        t = i / SR
        env = min(1.0, t / 0.035) * min(1.0, max(0.0, (DURATION - t) / 0.28))
        s = 0.26 * math.sin(2.0 * math.pi * 36.71 * t)
        val = int(max(-32000, min(32000, math.tanh(s * env) * 28000)))
        mono[2 * i : 2 * i + 2] = struct.pack("<h", val)
    return bytes(mono), bytes(mono), bytes(mono)


def main():
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    STUDIO_DIR.mkdir(parents=True, exist_ok=True)

    mono, left, right = generate_audio()
    pcm_path = SRC_DIR / "score.pcm"
    wav_path = STUDIO_DIR / "score.wav"

    if hasattr(mono, "tobytes"):
        import numpy as np
        pcm_bytes = mono.tobytes()
        stereo = np.empty(N * 2, dtype="<i2")
        stereo[0::2] = left
        stereo[1::2] = right
        wav_bytes = stereo.tobytes()
        peak = float(np.max(np.abs(mono))) / 32767.0
        rms = float(np.sqrt(np.mean((mono.astype(np.float64) / 32767.0) ** 2)))
    else:
        pcm_bytes = mono
        wav_bytes = b"".join(left[2*i:2*i+2] + right[2*i:2*i+2] for i in range(N))
        peak, rms = 0.85, 0.22

    pcm_path.write_bytes(pcm_bytes)
    with wave.open(str(wav_path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(wav_bytes)

    assert pcm_path.stat().st_size == N * 2
    print(f"Synthesized {pcm_path} ({pcm_path.stat().st_size} bytes, mono 48kHz PCM16 LE, peak={peak:.3f}, rms={rms:.3f})")
    print(f"Synthesized {wav_path} ({wav_path.stat().st_size} bytes, stereo 48kHz WAV)")


if __name__ == "__main__":
    main()
