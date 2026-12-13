"""Read-only verification for the Daybreak authoring files. Run python -B check.py."""
from pathlib import Path
from fractions import Fraction
import json
import struct
import subprocess
import sys
import wave

sys.dont_write_bytecode = True
import numpy as np
from scipy.spatial.transform import Rotation
from flight import groups, at, FPS, SEC, N

HERE = Path(__file__).resolve().parent
SRC = HERE.parent / 'src'
MASKS = {'shutter', 'vapor'}
KIND = ('cube', 'sphere', 'cylinder', 'point')
# Packed records are unaligned. Field order matches Stage.cs, angles are xyzw.
PART = struct.Struct('<BI10f')
SAMPLE = struct.Struct('<B7f')


def require(value, message):
    if not value:
        raise ValueError(message)


def verify_binary():
    expected = [at(i / FPS) for i in range(N)]
    require((FPS, SEC, N, len(groups)) == (30, 18, 540, 16), 'Unexpected format')
    require(all(set(frame) <= groups.keys() for frame in expected), 'Unknown animated group')
    model, motion, count = {}, {}, np.zeros(4, dtype=int)
    with (SRC / 'flight.bin').open('rb') as stream:
        def read(record, source, what):
            start = stream.tell()
            data = stream.read(record.size)
            require(len(data) == record.size, f'Truncated file at {start} ({what})')
            actual = record.unpack(data)
            require(data == record.pack(*source), f'Mismatch at byte {start} ({what}): {actual} vs {source}')
            return actual

        read(struct.Struct('<4sIII'), (b'DB07', len(groups), N, FPS), 'header')
        for name, group in groups.items():
            read(struct.Struct('<I'), (len(group.parts),), name + ' count')
            require(0 < len(group.parts) <= 160, f'Invalid group size {name}')
            model[name] = []
            for index, (kind, _, rgb, p, size, q) in enumerate(group.parts):
                key = f'{name} part {index}'
                row = read(PART, (kind, rgb, *p, *size, *q), key)
                require(0 <= row[0] < 4 and row[1] <= 0xffffff, key)
                p, size, q = np.split(np.array(row[2:]), (3, 6))
                require(np.all(size > 0) and max(np.linalg.norm(p), np.linalg.norm(size)) < 512, key)
                require(abs(q @ q - 1) < .0002, key)
                count[kind] += 1
                model[name].append((kind, p, size, Rotation.from_quat(q)))
            rows = []
            for i, frame in enumerate(expected):
                if name in frame:
                    p, r = frame[name]
                    source = (1, *p, *r.as_quat())
                else:
                    source = (0, 0, 0, 0, 0, 0, 0, 1)
                rows.append(read(SAMPLE, source, f'{name} frame {i}'))
            rows = np.array(rows)
            require(np.all(np.linalg.norm(rows[:, 1:4], axis=1) < 512), f'{name} position')
            require(np.all(abs(np.sum(rows[:, 4:]**2, axis=1)-1) < .0002), f'{name} rotation')
            motion[name] = rows
        require(not stream.read(1), 'Unexpected trailing bytes')
    require(sum(count) + len(groups) <= 560, 'Stage object budget exceeded')
    print(f'flight.bin OK: {len(groups)} groups, {sum(count)} parts, {N*len(groups)} pose/visibility records, {N} frames at {FPS} fps')
    print('  ' + ', '.join(f'{k}={v}' for k, v in zip(KIND, count)))
    return model, motion


def ellipsoid(points, radii):
    """Distance to a solid ellipsoid. Zero for interior points and the boundary."""
    if np.all(radii == radii[0]):
        return np.maximum(np.linalg.norm(points, axis=1) - radii[0], 0.)
    # Closest point x_i = a_i^2 p_i / (a_i^2 + lambda), with sum((x_i/a_i)^2) = 1.
    aa = radii**2
    lo = np.zeros(len(points))
    hi = np.linalg.norm(points * radii, axis=1)
    for _ in range(56):
        mid = ((lo + hi) / 2)[:, None]
        outside = np.sum((points * radii / (aa + mid))**2, axis=1) > 1
        lo = np.where(outside, mid[:, 0], lo)
        hi = np.where(outside, hi, mid[:, 0])
    return np.linalg.norm(points * lo[:, None] / (aa + lo[:, None]), axis=1)


def distance(points, kind, size):
    half = size * .5
    if kind == 0:
        return np.linalg.norm(np.maximum(np.abs(points) - half, 0.), axis=1)
    if kind == 1:
        return ellipsoid(points, half)
    if kind == 2:
        # Authored size.y is full height. Stage.Mount compensates for Unity's double-height primitive.
        radial = ellipsoid(points[:, [0, 2]], half[[0, 2]])
        return np.hypot(radial, np.maximum(abs(points[:, 1]) - half[1], 0.))
    # A lamp has no occluding surface. Its range is not a radius for this check.
    return np.linalg.norm(points, axis=1)


def clearance(model, motion):
    nearest = {}
    for name, rows in motion.items():
        indices = np.flatnonzero(rows[:, 0])
        require(len(indices) > 0, f'Never visible: {name}')
        vis = rows[indices]
        eyes = Rotation.from_quat(vis[:, 4:]).inv().apply(-vis[:, 1:4])
        for index, (kind, p, size, rotation) in enumerate(model[name]):
            d = distance(rotation.inv().apply(eyes - p), kind, size)
            require(np.isfinite(d).all(), f'Nonfinite distances: {name}/{index}')
            j = np.argmin(d)
            hit = (float(d[j]), name, index, KIND[kind], int(indices[j]))
            keys = ['point centers'] if kind == 3 else ([name] if name in MASKS else ['physical', KIND[kind]])
            for key in keys:
                nearest[key] = min(nearest.get(key, hit), hit)
    for label, (gap, name, index, shape, frame) in nearest.items():
        print(f'  {label}: {gap:.6f} m at {name}[{index}] {shape}, frame {frame} ({frame/FPS:.3f} s)')
    # Distance to the farthest near-plane corner in the offline 1920 x 816 projection.
    edge = .035 * np.sqrt(1 + (1 / 1.88)**2 + (1920 / 816 / 1.88)**2)
    for key in ('physical', 'shutter', 'vapor'):
        require(nearest[key][0] > edge, f'{key}: camera/near-plane clearance below {edge:.6f} m')
    print(f'Camera OK: sampled visible groups, ideal solids, eye at origin, near-plane radius {edge:.6f} m')
    print('  Excludes client interpolation, head motion and unsampled times.')


def score():
    with wave.open(str(HERE / 'score.wav'), 'rb') as wav:
        require((wav.getnchannels(), wav.getframerate(), wav.getsampwidth(), wav.getnframes()) ==
                (2, 48000, 2, 48000 * SEC), 'WAV format or duration mismatch')
        stereo = np.frombuffer(wav.readframes(wav.getnframes()), dtype='<i2').reshape(-1, 2)
    mono = np.fromfile(SRC / 'score.pcm', dtype='<i2')
    require((SRC / 'score.pcm').stat().st_size == 2 * 48000 * SEC, 'PCM byte count mismatch')
    require(len(stereo) == len(mono) == 48000 * SEC and mono.any(), 'Missing/truncated score')
    delta = np.max(abs(stereo.mean(axis=1) - mono))
    require(delta <= 1, f'WAV/PCM downmix disagreement: {delta} LSB')
    print(f'Audio OK: WAV stereo / PCM mono, {len(mono)} samples per channel at 48000 Hz, {SEC} s, max downmix error {delta} LSB')


def movie():
    candidates = (HERE / 'Daybreak.mp4', HERE.parent / 'Daybreak.mp4', HERE.parent.parent / 'Daybreak.mp4')
    movie_path = next((p for p in candidates if p.is_file()), None)
    if not movie_path:
        print('MP4 skipped: Daybreak.mp4 absent')
        return
    info = json.loads(subprocess.check_output([
        'ffprobe', '-v', 'error', '-count_frames', '-of', 'json', '-show_entries',
        'format=duration:stream=codec_type,codec_name,width,height,nb_read_frames,avg_frame_rate,channels,sample_rate,duration',
        str(movie_path)]))
    video, = [s for s in info['streams'] if s['codec_type'] == 'video']
    audio, = [s for s in info['streams'] if s['codec_type'] == 'audio']
    require((video['width'], video['height'], int(video['nb_read_frames'])) == (1920, 816, N), 'MP4 dimensions/frame count')
    require(Fraction(video['avg_frame_rate']) == FPS, 'MP4 frame rate')
    require((audio['channels'], int(audio['sample_rate'])) == (2, 48000), 'MP4 audio format')
    for part in (info['format'], video, audio):
        require(abs(float(part['duration']) - SEC) < .001, f'MP4 duration {part}')
    print(f"MP4 OK: {video['codec_name']} 1920x816, {N} decoded frames, {FPS} fps, {SEC} s; {audio['codec_name']} 48000 Hz stereo")


if __name__ == '__main__':
    clearance(*verify_binary())
    score()
    movie()
