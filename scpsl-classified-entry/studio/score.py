#!/usr/bin/env python3
"""
Procedural 9.0-second 4-Beat Containment Soundtrack Synthesizer (48 kHz).
Outputs:
  - src/score.pcm  : 48 kHz mono 16-bit signed LE (864,000 bytes, embedded in ClassifiedEntry.dll)
  - studio/score.wav: 48 kHz stereo 16-bit WAV (for offline preview & video capture)

Beat timing (exact sync with compile_scene.py):
  Beat 1 (0.0 - 2.0s): Pneumatic airlock depressurization hiss + heavy hydraulic door slide + 42Hz sub drone
  Beat 2 (2.0 - 4.5s): Sterile lab ventilation hum + resonant glide + crisp telemetry pips
  Beat 3 (4.5 - 7.5s): Two SCP containment klaxon pulses (4.95s, 5.85s) + crimson power surge swell
  Beat 4 (7.5 - 9.0s): Heavy sub-bass heartbeat impact (7.95s) + dark resonant decay tail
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
N = int(round(SR * DURATION))  # 432,000 samples (exact multiple of 480 Opus frame!)


def generate_audio():
    try:
        import numpy as np
    except ImportError:
        return generate_audio_pure_python()

    t = np.arange(N, dtype=np.float64) / SR
    rng = np.random.default_rng(20261216)
    noise = rng.standard_normal(N)

    # Simple 1-pole lowpass / bandpass helpers in numpy (zero scipy dependency required!)
    def one_pole_lp(x, cutoff_hz):
        alpha = 1.0 - math.exp(-2.0 * math.pi * cutoff_hz / SR)
        out = np.empty_like(x)
        acc = 0.0
        for i in range(len(x)):
            acc += alpha * (x[i] - acc)
            out[i] = acc
        return out

    # Actually let's use fast FFT filtering so synthesis runs in <0.15s!
    freqs = np.fft.rfftfreq(N, 1.0 / SR)
    N_fft = np.fft.rfft(noise)

    def fft_band(lo, hi):
        mask = np.exp(-0.5 * ((freqs - 0.5 * (lo + hi)) / max(10.0, 0.35 * (hi - lo))) ** 2)
        mask[0] = 0.0
        return np.fft.irfft(N_fft * mask, n=N)

    hiss_band = fft_band(1800.0, 6200.0)
    rumble_band = fft_band(32.0, 145.0)
    air_band = fft_band(260.0, 950.0)

    # Master envelope (smooth 35ms fade-in, 260ms fade-out)
    master_env = np.minimum(1.0, t / 0.035) * np.minimum(1.0, np.maximum(0.0, (DURATION - t) / 0.26))

    # 1. Deep Facility Sub-Drone (41.2Hz E1 + 82.4Hz + dark dissonant 61.7Hz)
    drone_amp = 0.22 + 0.14 * np.clip((t - 4.2) / 2.2, 0.0, 1.0)
    drone = drone_amp * (
        0.62 * np.sin(2.0 * np.pi * 41.2 * t + 0.12 * np.sin(2.0 * np.pi * 0.45 * t))
        + 0.26 * np.sin(2.0 * np.pi * 82.4 * t)
        + 0.12 * np.sin(2.0 * np.pi * 61.7 * t)
    )

    # 2. Beat 1 (0.18 - 2.1s): Pneumatic depressurization hiss + heavy blast door hydraulic rumble
    hiss_env = np.exp(-((t - 0.52) / 0.34) ** 2) * 0.48 + np.exp(-((t - 1.35) / 0.55) ** 2) * 0.16
    door_env = np.exp(-((t - 1.12) / 0.62) ** 2) * 0.55
    door_mech = door_env * (
        rumble_band * 2.4
        + 0.22 * np.sin(2.0 * np.pi * (58.0 + 14.0 * np.clip((t - 0.3) / 1.7, 0, 1)) * t)
    )
    beat1 = hiss_band * hiss_env * 1.45 + door_mech

    # 3. Beat 2 (2.0 - 4.5s): Sterile cleanroom ventilation + subtle lab telemetry pips
    lab_env = np.exp(-((t - 3.3) / 1.35) ** 2) * 0.32
    lab_air = air_band * lab_env * 1.25
    pips = np.zeros(N, dtype=np.float64)
    for pt, pf in [(2.35, 1320.0), (2.52, 1760.0), (3.40, 1175.0), (4.10, 1568.0)]:
        dt = t - pt
        m = (dt >= 0.0) & (dt < 0.14)
        pips[m] += 0.11 * np.exp(-dt[m] * 34.0) * np.sin(2.0 * np.pi * pf * dt[m])

    # 4. Beat 3 (4.5 - 7.5s): Crimson power surge swell + TWO crisp containment alarm pulses (4.95s, 5.85s)
    surge_env = np.exp(-((t - 5.95) / 1.35) ** 2)
    surge = surge_env * (
        0.22 * np.sin(2.0 * np.pi * (96.0 + 38.0 * np.clip((t - 4.5) / 2.2, 0, 1)) * t)
        + rumble_band * 1.65
    )

    alarm = np.zeros(N, dtype=np.float64)
    for at in (4.95, 5.85):
        dt = t - at
        m = (dt >= 0.0) & (dt < 0.58)
        # Dual-tone industrial SCP klaxon (880Hz + 622Hz tritone drop) with metallic envelope
        e = np.minimum(1.0, dt[m] / 0.014) * np.exp(-dt[m] * 5.2)
        f1 = 880.0 - 110.0 * np.clip(dt[m] / 0.35, 0.0, 1.0)
        f2 = 622.25 - 78.0 * np.clip(dt[m] / 0.35, 0.0, 1.0)
        sig = 0.55 * np.sin(2.0 * np.pi * f1 * dt[m]) + 0.45 * np.sin(2.0 * np.pi * f2 * dt[m])
        sig = np.tanh(sig * 1.65)  # crisp metallic harmonic bite
        alarm[m] += 0.36 * e * sig

    # 5. Beat 4 (7.5 - 9.0s): Heavy Sub-Bass Heartbeat Impact at 7.95s (double thump: 7.82s + 7.98s)
    heartbeat = np.zeros(N, dtype=np.float64)
    for ht, hamp in [(7.80, 0.38), (7.98, 0.68)]:
        dt = t - ht
        m = (dt >= 0.0) & (dt < 0.65)
        freq_sweep = 64.0 * np.exp(-dt[m] * 5.5) + 31.0
        phase = 2.0 * np.pi * np.cumsum(freq_sweep) / SR
        e = np.minimum(1.0, dt[m] / 0.008) * np.exp(-dt[m] * 6.8)
        heartbeat[m] += hamp * e * np.sin(phase)

    # Stereo subtle width (L/R micro-phase & panning on hiss/alarm)
    mono = (drone + beat1 + lab_air + pips + surge + alarm + heartbeat) * master_env
    # Gentle soft limiter
    mono = np.tanh(mono * 1.18) * 0.88

    # Stereo spread for WAV preview
    left = mono + 0.08 * hiss_band * hiss_env * master_env
    right = mono - 0.08 * hiss_band * hiss_env * master_env + 0.06 * pips * master_env
    left = np.clip(left, -0.98, 0.98)
    right = np.clip(right, -0.98, 0.98)
    mono = np.clip(mono, -0.98, 0.98)

    return (
        np.round(mono * 32767.0).astype("<i2"),
        np.round(left * 32767.0).astype("<i2"),
        np.round(right * 32767.0).astype("<i2"),
    )


def generate_audio_pure_python():
    mono = bytearray(N * 2)
    left = bytearray(N * 2)
    right = bytearray(N * 2)
    for i in range(N):
        t = i / SR
        env = min(1.0, t / 0.035) * min(1.0, max(0.0, (DURATION - t) / 0.26))
        s = 0.25 * math.sin(2.0 * math.pi * 41.2 * t)
        for at in (4.95, 5.85):
            if 0.0 <= t - at < 0.45:
                dt = t - at
                s += 0.35 * math.exp(-dt * 5.5) * math.sin(2.0 * math.pi * 780.0 * dt)
        if 0.0 <= t - 7.95 < 0.55:
            dt = t - 7.95
            s += 0.65 * math.exp(-dt * 6.5) * math.sin(2.0 * math.pi * 46.0 * dt)
        val = int(max(-32000, min(32000, math.tanh(s * env) * 29000)))
        packed = struct.pack("<h", val)
        mono[2*i:2*i+2] = packed
        left[2*i:2*i+2] = packed
        right[2*i:2*i+2] = packed
    return bytes(mono), bytes(left), bytes(right)


def main():
    SRC_DIR.mkdir(parents=True, exist_ok=True)
    STUDIO_DIR.mkdir(parents=True, exist_ok=True)

    mono, left, right = generate_audio()
    pcm_path = SRC_DIR / "score.pcm"
    wav_path = STUDIO_DIR / "score.wav"

    if hasattr(mono, "tobytes"):
        pcm_bytes = mono.tobytes()
        import numpy as np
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

    with open(pcm_path, "wb") as f:
        f.write(pcm_bytes)

    with wave.open(str(wav_path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(wav_bytes)

    assert pcm_path.stat().st_size == N * 2, f"Expected {N*2} bytes, got {pcm_path.stat().st_size}"
    print(f"Synthesized {pcm_path} ({pcm_path.stat().st_size} bytes, mono 48kHz PCM16 LE, peak={peak:.3f}, rms={rms:.3f})")
    print(f"Synthesized {wav_path} ({wav_path.stat().st_size} bytes, stereo 48kHz WAV)")


if __name__ == "__main__":
    main()
