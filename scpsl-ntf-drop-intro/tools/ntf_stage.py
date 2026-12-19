"""Flight and cabin spatial choreography, shared by the LabAPI stage and offline renderer."""

import math
import struct
from pathlib import Path

import numpy as np
from airframe import build_cabin, build_exterior
from flight import formation_exit, intercept, wings
from operators import SUITS, actor, build_operator
from rig import (
    CROSSINGS,
    CUT_FRAMES,
    DURATION,
    FORM_PHASE,
    FRAMES,
    HANDOFF,
    HZ,
    LEAD_PLANT,
    MAX_GROUPS,
    MAX_TOYS,
    NUM_LIGHTS,
    RESERVED_TOYS,
    SCOUT_PHASE,
    V,
    action_time,
    ease,
    ease_in,
    ease_out,
    lerp,
    look,
    names,
    parts,
    rot,
    tr,
)
from scipy.spatial.transform import Rotation


def build_all():
    parts.clear()
    names.clear()
    build_exterior()
    build_cabin()
    for tag in SUITS:
        build_operator(tag)


def snow(G, t, z):
    # Two moving banks with a staggered wrap so no empty frames on the approach.
    for i, name in enumerate(("snow_a", "snow_b")):
        advance = (t * 15.7 + i * 8.7) % 17.4
        G[name] = tr((-0.5 + advance * 0.06, 3.7 - 0.23 * advance, z + advance - 0.37), rot(0, 0, -15))


def pose(seconds):
    t = action_time(seconds)
    G = dict.fromkeys(names, tr(s=0))
    sin, cos = math.sin, math.cos
    vib = V(0.004 * sin(t * 21.6), 0.006 * cos(t * 26) + 0.003 * sin(t * 14), 0)
    cold = V(0.61, 0.8, 1)
    signal = V(1, 0.046, 0.019)
    dark = (V(0, 0, 0), V(0, 0, 0), 1, 0)
    if 2.65 <= t < 17.90:
        G["cabin"] = G["lamp_red" if t < 12.8 else "lamp_green"] = tr()
        lower_angle = 88 * (1 - ease(seconds, 4.16, 5.98))
        G["ramp"] = tr((0, 0, 4.55), rot(-lower_angle, 0, 0))
        # Separate leaves of the rear door. Let a thin slit of light appear
        # above the moving threshold, then lift the upper leaf past the scout.
        sill = 3.15 * sin(math.radians(lower_angle))
        gap = 0.19 + 0.48 * ease(seconds, 4.89, 5.68)
        top = max(sill + gap, 1.02 + 0.59 * ease(seconds, 5.63, 6.28) + 0.15 * ease(seconds, 7.38, 8.75))
        angle = math.degrees(math.asin((2.23 - top) / 3.47))
        if seconds < 8.3:
            G["hood"] = tr((0, 2.37, 4.64), rot(angle, 0, 0))
        # Endpoints stay pinned to the moving ramp and fixed door jamb.
        for side in (-1, 1):
            lower = (G["ramp"] @ V(1.473 * side, 0.236, 1.52, 1))[:3]
            upper = V(1.473 * side, 1.94, 4.535)
            arm = upper - lower
            G["strut" + str(side)] = tr(
                0.5 * (lower + upper), rot(x=math.degrees(math.atan2(arm[2], arm[1]))), np.linalg.norm(arm)
            )
        if t < 7.45:
            G["ramp_glow"] = tr()
            # Keep the escorts on matching trajectories across the ramp cut.
            u = (t - 4.8) / 2.65
            G["escortL"] = tr((5.92 + 1.73 * u, 0.56 - 0.27 * u, 26), rot(2, 7, 7 - 18 * u), 0.87)
            G["escortR"] = tr((0.73 + 1.57 * u, 1.69 - 0.22 * u, 23), rot(-1, 12, 23 - 17 * u), 1.08)
            G["snow_a"] = tr((0, 2, 24 + t % 1.5 * 6))

    if t < 2.65:
        eye, aim, roll, world_lights = intercept(G, seconds)
    elif t < 4.80:
        # Slightly offset the tracks so the dolly passes the service aisle.
        u = (t - 2.65) / 2.15
        for i, (x, z) in enumerate([(0.85, -1.8), (-0.87, -0.06), (0.86, 1.39)], start=1):
            s = 1 if x < 0 else -1
            actor(
                G,
                "op" + str(i + 1),
                t,
                (x, 0.014, z),
                yaw=67 * s,
                head_yaw=s * (-37 + 10 * sin(t * 2 + i)),
                nod=8 * cos(i + t * 1.3),
                check=ease(t, 3.4, 4.12) if i == 3 else 0,
            )

        # The scout takes two steps to the threshold before crouching, already
        # in the next shot's exact pose by the time we cut over his shoulder.
        def scout_path(s):
            return lerp((-0.84, 0.031, 3.33), (-0.39, 0.031, 4.46), ease(s, 3.06, 4.18))

        settle = ease(t, 3.74, 4.52)
        actor(
            G,
            "op1",
            t,
            scout_path,
            yaw=18 + 43 * settle,
            head_yaw=19 - 23 * (1 - settle),
            nod=17 * settle,
            walk=0.74 * ease(t, 2.84, 3.33) * (1 - ease(t, 3.75, 4.22)),
            phase=SCOUT_PHASE,
            crouch=settle,
            check=0.34,
        )
        # Roll down from the ceiling toward the aisle at boot height.
        tilt = ease(u, 0.13, 0.61)
        eye = (
            V(
                -0.22 + 0.41 * u,
                0.245 + 0.037 * sin(7 * u),
                -4.76 + 5.39 * (0.68 * u + 0.32 * ease(u, 0.0, 1.0)),
            )
            + vib
        )
        aim = eye + V(0.128 * sin(u * 7.0), 4.54 * (1.0 - tilt) + 0.18 + 0.64 * ease(u, 0.62, 1.0), 6.2)
        roll = -3.7 + 6.9 * tilt + 1.33 * sin(t * 4.8)
        world_lights = [
            (V(-1, 2.23, -1.98), signal, 5.3, 1.48),
            (V(0.96, 2.23, 1.53), signal, 5.4, 1.62 + 0.25 * sin(t * 6.4)),
            (V(0, 1.87, 5.65), cold, 13, 0.1 + 10.4 * ease(t, 3.74, 4.79)),
            (V(-1.25, 0.35, 2.75), signal, 5, 1.68),
            (V(0.4, 1.25, -4), cold, 6, 0.55),
        ]
    elif t < 7.45:
        # Observer shifts weight before crossing the lens. 180° cut in the shoulder wipe.
        u = (t - 4.8) / 2.65
        rise = ease(t, 6.5, 7.22)
        cross = ease(t, 6.85, 7.45)
        actor(
            G,
            "op1",
            t,
            (-0.39 + 0.80 * cross, 0.031, 4.46 - 0.81 * cross),
            lean=43 * (1 - rise),
            yaw=61 + 14 * ease(t, 4.8, 5.54) + 97 * ease(t, 6.49, 7.35),
            head_yaw=19 + 20 * ease(t, 6.27, 6.93) - 38 * cross,
            nod=17 - 15 * rise - 8 * ease(t, 5.40, 6.24),
            crouch=1 - rise,
            check=0.19 + 0.54 * rise,
            relax=0.63 * (1 - rise),
        )
        creep = ease_out(t, 4.8, 5.76)
        eye = (
            V(
                0.375 - 0.23 * creep,
                1.26 - 0.32 * creep + 0.10 * rise,
                1.73 + 1.865 * creep + 0.21 * u - 0.94 * rise,
            )
            + vib
        )
        aim = V(-0.04 + 0.46 * creep, 0.15 + 0.82 * creep + 1.75 * rise, 8.80)
        roll = -5.2 + 4.3 * creep + 1.2 * sin(5 * u)
        world_lights = [
            (V(-1.24, 1.65, 3.31), signal, 4.9, 7.1),
            (V(1.21, 1.6, 3.27), signal, 4.1, 0.82),
            (V(-0.43, 2.68, 6.68), cold, 12, 11.7),
            (V(0.93, 0.22, 6.34), cold, 7, 1.8),
            dark,
        ]
    elif t < 11.75:
        # A single track, continuous footsteps. The third hand releases its grip
        # to touch the earpiece, while the other hand holds the equipment steady.
        u = (t - 7.45) / 4.3
        # Reverse the camera as the third shoulder clears. Meet the leader on
        # the last downbeat at the same aisle position as the overhead shot.
        camz = 2.38 + 1.65 * (1.0 - ease_out(t, 7.45, 8.74)) + 1.74 * u - 1.76 * ease(t, 10.56, 11.82)
        eye = (
            V(0.055 * sin(3.08 * t), 1.49 + 0.052 * sin(2.63 * t) - 0.11 * ease(t, 10.94, 11.75), camz)
            + vib * 0.84
        )
        aim = V(
            0.028 + 0.12 * sin(t * 4.0), 1.19 + 0.32 * ease(t, 7.45, 8.7) - 0.31 * ease(t, 10.85, 11.6), -1.54
        )
        roll = 1.65 * sin(3.08 * t - 0.66)
        for i, (beat, lane, exitx, speed) in enumerate(CROSSINGS):
            off = beat - t
            if off < -0.24:
                continue
            z_at_close = 2.38 + 1.74 * (beat - 7.45) / 4.3 - (0.37 if i < 3 else 2.83)

            def path(s, lane=lane, exitx=exitx, beat=beat, z_at_close=z_at_close, speed=speed):
                return V(
                    lane + (exitx - lane) * ease(s, beat - 0.91, beat + 0.055),
                    0.033,
                    z_at_close + (s - beat) * speed,
                )

            turn = ease(t, beat - 1.04, beat - 0.14)
            direction = [1, 1, -1, 0][i]
            tap = ease(t, 9.60, 10.13) * (1 - ease(t, 10.36, 10.66)) if i == 2 else 0
            actor(
                G,
                "op" + str(i + 1),
                t,
                path,
                yaw=direction * (4 + 11 * turn),
                head_yaw=direction * (-22 * turn + 7 * math.cos(t * 5 + i)) if i < 3 else -9 + 10 * turn,
                nod=7 * (1 - turn) + tap * 12,
                walk=1,
                phase=beat + LEAD_PLANT,
                lean=2.4 + 1.6 * sin(4.2 * t + i),
                tap=tap,
                check=[0.21, ease(t, 8.66, 9.35), 0.12, ease(t, 10.65, 11.31)][i],
            )
        world_lights = [
            (V(-1.1, 1.86, 1.15), signal, 5.6, 4.07 + 0.72 * sin(8 * t)),
            (V(1.2, 2.23, -1.34), signal, 6, 2.45),
            (V(-0.69, 2.21, 4.66), cold, 7.25, 1.04),
            (V(1.15, 1.15, 3.53), signal, 4.45, 1.51),
            (V(0.25, 2.32, -4.3), cold, 5, 0.75),
        ]
    elif t < 12.8:
        u = (t - 11.75) / 1.05
        push = ease(t, 11.83, 12.17) * (1 - ease(t, 12.37, 12.78))
        actor(
            G,
            "op4",
            t,
            lambda s: V(-0.156 - 0.09 * ease(s, 11.75, 12.8), 0.033, 1.313 + 0.657 * (s - 11.75)),
            yaw=7,
            head_yaw=13 - 18 * u,
            nod=6 - 11 * u,
            walk=0.64,
            phase=11.25,
            signal=push,
            check=0.25,
            lean=4.5 * push,
        )
        actor(G, "op3", t, (0.638, 0.032, 2.98), yaw=129 - 112 * ease(t, 11.81, 12.9), head_yaw=-27)
        actor(G, "op1", t, (-1.018, 0.032, 2.6), yaw=36, head_yaw=21 - 25 * u)
        actor(G, "op2", t, (0.95, 0.032, 1.91), yaw=-22, head_yaw=12)
        eye = lerp((-0.92, 2.42, 3.97), (-0.70, 2.39, 3.84), u)
        aim = V(0.02, 0.98, 1.4 + 0.59 * u)
        roll = 24.5 - 5.0 * u
        world_lights = [
            (V(-1.3, 1.64, 0.9), signal, 6, 3.6),
            (V(0.48, 2.36, -0.81), signal, 5, 2.18),
            (V(0.18, 1.81, 4.26), cold, 6.8, 1.76),
            (V(1.09, 0.86, 2.53), signal, 4, 1.42),
            dark,
        ]
    elif t < 17.90:
        # The light turns green locally. Keep blue front light and a warm bounce
        # from the cargo frame, without tinting the whole squad mint green.
        G["skybox"] = tr()
        a = ease(t, 12.8, 13.83)
        b = ease(t, 13.17, 14.35)
        c = ease(t, 13.38, 14.48)
        d = ease(t, 12.82, 13.99)
        actor(
            G,
            "op4",
            t,
            lambda s: V(-0.251, 0.033, 1.964 + 0.586 * ease(s, 12.62, 13.79)),
            yaw=-13 + 6 * ease(t, 14.13, 15.86),
            head_yaw=12 - 16 * ease(t, 14.63, 15.46) + 13 * ease(t, 15.58, 16.67),
            nod=9 - 7 * a + 1.3 * sin(2.1 * t) + 5 * ease(t, 15.0, 15.34) * (1 - ease(t, 15.34, 15.73)),
            walk=0.72 * (1 - a),
            phase=FORM_PHASE["op4"],
            check=0.9 - 0.78 * a,
            relax=ease(t, 13.82, 14.68),
        )
        actor(
            G,
            "op3",
            t,
            lambda s: V(0.746 - 0.336 * ease(s, 13.07, 14.18), 0.033, 2.994 - 0.756 * ease(s, 13.07, 14.18)),
            yaw=-38 + 21 * d,
            head_yaw=48 - 20 * ease(t, 13.8, 15.42) - 18 * ease(t, 15.52, 16.33),
            nod=12 - 8 * ease(t, 14.03, 15.62),
            walk=0.57 * (1 - d),
            phase=FORM_PHASE["op3"],
            check=0.28 + 0.36 * ease(t, 14.65, 15.77),
            lean=4.5 * ease(t, 14.09, 14.89),
        )
        actor(
            G,
            "op2",
            t,
            lambda s: V(0.95 + 0.06 * ease(s, 13.17, 14.35), 0.025, 1.97 + 0.109 * ease(s, 13.17, 14.35)),
            yaw=-25 + 5 * b,
            head_yaw=-4 + 27 * ease(t, 14.43, 16.04),
            nod=4 - 2 * b + 2.1 * sin(t * 3.11),
            walk=0.085 * (1 - b),
            phase=FORM_PHASE["op2"],
            check=0.72 - 0.49 * ease(t, 14.90, 16.50),
            relax=0.13 + 0.32 * ease(t, 15.05, 16.77),
        )
        actor(
            G,
            "op1",
            t,
            lambda s: V(-1.032 - 0.008 * ease(s, 13.23, 14.36), 0.025, 2.62 - 0.51 * ease(s, 13.23, 14.36)),
            yaw=26 - 8 * c,
            head_yaw=3 - 24 * ease(t, 14.01, 15.32),
            nod=3 + 4 * sin(t * 2),
            walk=0.42 * (1 - c),
            phase=FORM_PHASE["op1"],
            check=0.1,
            tap=0.95 * ease(t, 14.14, 14.68) * (1 - ease(t, 15.36, 15.96)),
        )
        u = ease(t, 12.99, 14.4)
        hold = ease(t, 14.4, 17.12)
        pull = ease_in(seconds, 17.645, 18.19)
        eye = lerp((-0.265, 1.431, 2.865), (0.0, 1.132, 3.84), u) + V(0.047 * hold, -0.064 * hold, 0.164 * hold)
        # Match the dolly to the captain's footfall. Keep the raised optics
        # inside the matte even during the quick approach from 13.1 to 13.7.
        eye[2] += 0.586 * (ease(t, 12.62, 13.79) - u)
        aim = lerp((-0.25, 1.43, 1.93), (0.0, 1.34, 2.07), u)
        roll = (-2.75 * u + 1.85 * hold) * (1 - pull)
        eye = lerp(eye, (0, 2.35, 24), pull)
        aim = lerp(aim, (0, 1.28, 2.09), pull)
        aim[1] += 0.26 * ease(seconds, 17.62, 17.86) * (1.0 - ease(seconds, 17.88, 18.10))
        if t >= 17.25:
            snow(G, t, eye[2] - 2)
            wings(G, tr((0, 2.54, -0.51), rot(0, 180, 0)), seconds)
        world_lights = [
            (V(-1.29, 1.71, 1.5), V(0.027, 0.94, 0.42), 3.45, 1.63),
            (V(-1.07, 2.02, 4.29), V(0.73, 0.86, 1), 7.6, 2.31 + 2.82 * pull),
            (V(1.28, 2.21, 3.16), V(1, 0.91, 0.76), 4.73, 3.65),
            (V(1.33, 0.84, 1.81), V(1, 0.41, 0.17), 3.27, 0.96),
            (V(0.045, 2.29, 0.12), V(0.17, 0.62, 0.88), 5.61, 2.38),
        ]
    elif seconds < HANDOFF:
        eye, aim, roll, world_lights = formation_exit(G, seconds)
    else:
        # No toy is active on the live map. The preview fades out under cover.
        eye, aim, roll = V(0, 0, 0), V(0, 0, -1), 0
        world_lights = [dark] * NUM_LIGHTS

    view = look(eye, aim, roll)
    group_mats = np.stack([G[name] for name in names])
    assert len(world_lights) == NUM_LIGHTS
    cam_lights = np.array(
        [[*(view[:3, :3] @ p + view[:3, 3]), *rgb, r, intensity] for p, rgb, r, intensity in world_lights],
        np.float32,
    )
    return group_mats, view, eye, cam_lights


def project_operator_anchors(sample_t=16.35):
    group_mats, view, _, _ = pose(sample_t)
    fy = 1.0 / math.tan(math.radians(60.0) * 0.5)
    fx = fy / (16.0 / 9.0)
    anchors = {}
    for tag in ("op1", "op4", "op3", "op2"):
        idx = names.index(f"{tag}_torso")
        cam_mat = view @ group_mats[idx]
        p = (cam_mat @ np.array([0.0, 0.14, 0.16, 1.0]))[:3]
        ndc_x = (p[0] * fx) / (-p[2])
        ndc_y = (p[1] * fy) / (-p[2])
        px = (ndc_x * 0.5 + 0.5) * 1920.0
        py = (0.5 - ndc_y * 0.5) * 1080.0
        anchors[tag] = (round(float(px), 1), round(float(py), 1), round(float(-p[2]), 2))
    return anchors


def bake(out_path):
    build_all()
    out_path = Path(out_path)
    out_path.parent.mkdir(parents=True, exist_ok=True)

    num_groups = len(names)
    num_parts = len(parts)
    total_toys = num_groups + num_parts + NUM_LIGHTS + RESERVED_TOYS
    assert num_groups <= MAX_GROUPS, f"Too many groups: {num_groups}"
    assert total_toys <= MAX_TOYS, (
        f"Exceeded 650 toy budget: {total_toys} (parts={num_parts}, groups={num_groups})"
    )

    mirror = np.diag([1.0, 1.0, -1.0])

    def to_unity_quat(R):
        return Rotation.from_matrix(mirror @ R @ mirror).as_quat()

    with open(out_path, "wb") as f:
        f.write(struct.pack("<7i", 2, HZ, FRAMES, num_groups, num_parts, NUM_LIGHTS, len(CUT_FRAMES)))
        f.writelines(struct.pack("<i", cf) for cf in CUT_FRAMES)
        for g, kind, mat, size, rgb, glow in parts:
            pos_u = mirror @ mat[:3, 3]
            q_u = to_unity_quat(mat[:3, :3])
            f.write(struct.pack("<iB10f3Bf", g, kind, *pos_u, *q_u, *size, *rgb, glow))
        all_lights = []
        for fr in range(FRAMES):
            t = fr / float(HZ)
            group_mats, view, _, cam_lights = pose(t)
            all_lights.append(cam_lights)
            cam_groups = view @ group_mats
            for a in cam_groups:
                s = float(np.linalg.norm(a[:3, 0]))
                if s > 1e-4:
                    p_u = mirror @ a[:3, 3]
                    q_u = to_unity_quat(a[:3, :3] / s)
                else:
                    p_u = (0.0, 0.0, 0.0)
                    q_u = (0.0, 0.0, 0.0, 1.0)
                    s = 0.0
                assert np.isfinite([*p_u, *q_u, s]).all()
                f.write(struct.pack("<8f", *p_u, *q_u, s))
        for cam_lights in all_lights:
            for i in range(NUM_LIGHTS):
                p_u = mirror @ cam_lights[i, 0:3]
                rgb = cam_lights[i, 3:6]
                rng_m = float(cam_lights[i, 6])
                inten = float(cam_lights[i, 7])
                f.write(struct.pack("<8f", *p_u, *rgb, rng_m, inten))

    anchors = project_operator_anchors(16.35)
    print(
        f"Baked {out_path}: {num_parts} parts, {num_groups} groups, {NUM_LIGHTS} lights -> {total_toys}/650 AdminToys, {FRAMES} frames ({DURATION:.2f}s), size={out_path.stat().st_size:,} bytes"
    )
    print(f"Cut frames: {CUT_FRAMES}")
    print(f"Act 6 projected 1920x1080 waist anchors @ 16.35s: {anchors}")


if __name__ == "__main__":
    root = Path(__file__).resolve().parent.parent
    bake(root / "assets" / "NtfDrop.stage")
