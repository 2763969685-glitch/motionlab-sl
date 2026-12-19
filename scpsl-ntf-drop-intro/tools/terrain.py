"""Original, seeded height field for the 3D chase preview.

The SL build uses the matching low-detail coast group. This surface is sampled
in world metres, so perspective, parallax and camera banking all follow the shot.
"""

import numpy as np
from scipy.ndimage import gaussian_filter, map_coordinates


def landscape(width=2048, height=1536):
    random = np.random.default_rng(110226)
    z, x = np.mgrid[0 : 288 : complex(height), -192 : 192 : complex(width)].astype("f4")

    def channel(x, z, f):
        rng = random.standard_normal((256, 256), dtype="f4")
        return map_coordinates(rng, (z * f, x * f), order=1, mode="grid-wrap")

    # Displace the fractal ridges and shoreline in metres, before normal generation.
    u = x + 6.1 * channel(x, z, 0.033) + 1.18 * channel(x, z, 0.118) + 0.23 * channel(x, z, 0.61)
    v = z + 4.6 * channel(x, z, 0.035) + 1.46 * channel(x, z, 0.126) + 0.30 * channel(x, z, 0.57)
    bed = np.full_like(u, -33.0)
    for cx, cz, h, fall in [
        (-146, 198, 27, 0.70),
        (-108, 154, 27, 0.76),
        (-73, 178, 39, 0.92),
        (-48, 152, 23, 0.83),
        (-16, 191, 42, 0.84),
        (20, 164, 27, 0.77),
        (46, 189, 39, 0.92),
        (83, 185, 32, 0.78),
        (120, 159, 30, 0.88),
        (152, 185, 44, 0.83),
        (-91, 113, 13, 0.73),
        (-55, 121, 8, 0.79),
        (72, 118, 11, 0.54),
        (109, 101, 13, 0.67),
        (-55, 73, -10, 0.35),
        (58, 62, -14, 0.31),
        (-92, 68, -4, 0.46),
        (29, 112, -14, 0.44),
        (-25, 145, -13, 0.38),
        (-48, 39, -17, 0.26),
    ]:
        bed = np.maximum(bed, h - np.hypot(u - cx, (v - cz) * 1.33) * fall)
    ridges = np.zeros_like(u)
    decay = np.ones_like(u)
    for scale, gain in [
        (0.066, 8.0),
        (0.149, 4.56),
        (0.32, 2.52),
        (0.66, 1.27),
        (1.35, 0.66),
        (2.67, 0.28),
        (4.87, 0.102),
    ]:
        wave = channel(u * 0.71 + x * 0.29, v * 0.55 + z * 0.45, scale)
        value = 1.0 - np.minimum(abs(wave) * 0.74, 1.0)
        ridges += gain * (value - 0.61) * decay
        decay = 0.55 + 0.45 * value
    bed += ridges * np.clip((bed + 36) * 0.035, 0.26, 1.0)
    bed = gaussian_filter(bed, 0.7)
    # Keep enough horizon for the chase by lowering the distant snow line.
    height_above_sea = np.maximum(0.0, bed + 22.0)
    bed -= 0.175 * height_above_sea
    # Snow gathers in shaded gullies and on gentler inclines.
    dz, dx = np.gradient(gaussian_filter(bed, 1.6), 288 / (height - 1), 384 / (width - 1))
    inv = 1.0 / np.sqrt(1.0 + dx * dx + dz * dz)
    nx, ny, nz = -dx * inv, inv, -dz * inv
    sun = np.clip(-0.76 * nx + 0.59 * ny - 0.27 * nz, 0.0, 1.0)
    shadow = np.zeros_like(bed)
    for offset in (3, 7, 14, 25, 40, 75):
        sample = np.roll(bed, (int(offset * 0.36), offset), (0, 1))
        shadow = np.maximum(shadow, (sample - bed) / (0.19 * offset))
    lit = sun * (1.0 - 0.86 * np.clip((shadow - 0.51) * 2.45, 0.0, 1.0))
    snowline = (bed + 3.8) * 0.073 + (ny - 0.61) * 3.15 + 0.41 * channel(x, z, 0.27) + 0.26 * channel(x, z, 1.2)
    snow = np.clip((snowline + 0.33) * 1.45, 0.0, 1.0)
    albedo = channel(x, z, 0.71) * 0.1 + channel(x, z, 0.098) * 0.1 + 0.76
    return np.ascontiguousarray(np.stack([bed, lit, snow, albedo], axis=-1), dtype="f2")
