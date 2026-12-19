"""Check the baked animation, UI timing and muxed exports. Run from any directory."""

import argparse
import json
import subprocess
import sys
from pathlib import Path

import numpy as np
from scipy.io import wavfile

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import ntf_stage as author
import preview_render as player
from rig import (
    BLEND,
    HANDOFF,
    INTRO_SAMPLES,
    RESUME_SAMPLES,
    SAMPLES,
    SKIP_SAMPLES,
    compact_mix,
    playback_frame,
)


def require(value, message):
    if not value:
        raise ValueError(message)


def approach(clip):
    """Test projection against normalized visual landmarks without glow, HUD or blur."""
    box = author.names.index("wingbox")
    nose = author.names.index("airlift")
    y, x = np.mgrid[-54:55, -96:97]
    rays = np.stack([x / 54 * np.tan(np.pi / 6), y / 54 * np.tan(np.pi / 6), -np.ones_like(x)], axis=-1)
    tips = [np.array([s * 12.34, 0.75, 1.33, 1]) for s in (-1, 1)]
    coverage = {}
    wings = {}
    for key in range(66):
        world = clip["motion"][key].swapaxes(-1, -2)
        pose = world[nose]
        projected = [world[box] @ tip for tip in tips]
        left, right = [0.5 + 0.5 * pt[0] / (-pt[2] * np.tan(np.pi / 6) * 16 / 9) for pt in projected]
        wings[key] = right - left
        if key >= 41:
            require(left < 0 and right > 1, f"visible wingtip at {key}")
        origin = np.linalg.inv(pose)[:3, 3]
        require(origin[2] > 8.10, "radome passed clipping plane")
        mask = np.zeros(x.shape, dtype=bool)
        for shape in clip["bytype"][2]:
            if int(shape[-1]) != nose:
                continue
            radii = np.array(shape[16:19]) * 0.5
            center = (origin - shape[12:15]) / radii
            direction = rays @ pose[:3, :3] / radii
            b = direction @ center
            mask |= (b < 0) & (b * b >= (center @ center - 1) * (direction**2).sum(axis=-1))
        coverage[key] = mask.mean()
    # Source frame 59 to 60 is an immediate 2.6x wing reveal. No continuous
    # approach or auto-ease is allowed over that small aircraft hold.
    require(0.252 < wings[19] < 0.268 and 0.667 < wings[20] < 0.700, "first focal change")
    require(2.55 < wings[20] / wings[19] < 2.68, "formation punch-in ratio")
    require(0.730 < wings[40] < 0.758 and 1.08 < wings[41] < 1.16, "second focal change")
    require(all(wings[i + 1] > wings[i] for i in range(20, 40)), "formation drift reversed")
    require(
        coverage[41] > coverage[40] * 2.15 and coverage[57] > coverage[56] * 1.30,
        "forebody must jump in scale at each beat",
    )
    require(
        0.035 < coverage[58] - coverage[57] < 0.095
        and abs(coverage[59] - coverage[58]) < 0.012
        and coverage[60] - coverage[59] > 0.12,
        "lost the freeze before final punch",
    )
    require(
        0.66 < coverage[62] < 0.95 and min(coverage[k] for k in range(63, 66)) == 1.0,
        "nose must black out before the cabin opens",
    )
    for f in range(190):
        key = int(playback_frame(f / 3) + 1e-7)
        expect = {174: 57, 179: 60}.get(f, f // 3)
        require(key == expect, f"wrong exposure key at frame {f}")
    for start in (20, 41, 57, 58, 60, 62):
        for t in (start - 2 / 3, start - 1 / 3):
            require(
                np.array_equal(player.sample_stage(clip, t)[0], clip["motion"][start - 1]),
                f"shutter bridged zoom {start}",
            )
    print("16:9, 60 degree wing spans:", {k / 20: f"{wings[k]:.2%}" for k in (19, 20, 40, 41)})
    print(
        "Unmasked nose coverage:", {k / 20: f"{coverage[k]:.2%}" for k in (40, 41, 54, 56, 57, 59, 60, 62, 63)}
    )
    # Fast escort motion should interpolate continuously. Both adjacent
    # transforms are active and no bank is wrapping.
    for g, key in (("escortL", 380), ("escortR", 388)):
        j = author.names.index(g)
        a, b = clip["poses"][key : key + 2, j]
        mid = player.sample_stage(clip, key + 0.5)[0][j, 3, :3]
        require(np.linalg.norm(a[:3] - b[:3]) > 4 and np.allclose(mid, 0.5 * (a[:3] + b[:3])), f"strobing {g}")
    for name, sign, first, last in (("escortL", 1, 379, 383), ("escortR", -1, 387, 391)):
        track = clip["poses"][:, author.names.index(name)]
        require(sign * track[first, 0] > 1 and sign * track[last, 0] < -3, f"jet crossing {name}")
        require(track[first, 1] > 0 and track[last, 1] < -3, f"jet dive {name}")
        require((track[last:434, 7] > 0).all(), f"vanished jet {name}")
        wing = -track[last:434, 7] * 7.88 / track[last:434, 2]
        require(np.all(np.diff(wing) < 0.0005), f"jet size reversal {name}")
    crew = author.names.index("op1_torso")
    require(
        crew == clip["groups"] - 52 and author.names[crew::13] == [f"op{i}_torso" for i in range(1, 5)],
        "crew shader layout mismatch",
    )
    require(clip["poses"][364:434, author.names.index("coast"), 7].min() > 0, "missing chase scenery")
    require(not clip["poses"][434:, :, 7].any(), "stage should be off after transfer")


def stages():
    author.build_all()
    clip = player.load_stage(player.STAGE_PATH)
    require(clip["cuts"] == (20, 41, 57, 58, 60, 62, 66, 113, 166, 252, 271, 364, 434), "shot boundaries")
    require(
        clip["count"] == len(author.parts) and clip["groups"] == len(author.names),
        "stage does not match source",
    )
    require(clip["count"] + clip["groups"] + clip["num_lights"] + 2 <= 650, "toy budget")
    groups = np.array([int(p[-1]) for kind in clip["bytype"] for p in kind])
    approach(clip)
    for compact, expected in ((False, 650), (True, 639)):
        keys = np.r_[0:66, 172:434] if compact else np.arange(434)
        used = (clip["poses"][keys, :, 7] > 0).any(axis=0)
        require(used[author.names.index("coast")], "coast missing from in-game chase")
        n = int(used.sum() + used[groups].sum() + clip["num_lights"] + 2)
        require(n == expected, f"unexpected peak toy allocation {n}")
        print(
            f"Compact {compact}, roots {used.sum()}, pieces {used[groups].sum()}, "
            f"lights {clip['num_lights']}, with waypoint and speaker {n}"
        )
    for cut in clip["cuts"]:
        matrices, lamps = player.sample_stage(clip, cut - 1 / 3)
        require(
            np.array_equal(matrices, clip["motion"][cut - 1])
            and np.array_equal(lamps, clip["lights"][cut - 1]),
            f"blend at cut {cut}",
        )
    for k, name in enumerate(author.names):
        if not name.startswith("op"):
            continue
        scale = clip["poses"][:, k, 7]
        require(np.all(np.abs(scale[scale > 0] - 1.0) < 0.001), f"stretched limb {name}")
    # Different coordinate systems. Compare actual decoded transforms to authoring
    # space for every visible joint and both endpoints of every light track.
    for i in range(clip["frames"]):
        rig, view, _, lamps = author.pose(i / clip["hz"])
        actual = clip["motion"][i].swapaxes(-1, -2)
        visible = np.linalg.norm(rig[:, :3, 0], axis=1) > 0.0001
        require(np.array_equal(visible, clip["poses"][i, :, 7] > 0), f"visibility at {i}")
        require(np.allclose(actual[visible], view @ rig[visible], rtol=0, atol=0.00002), f"pose {i}")
        lamps[:, 6] = np.maximum(0.1, lamps[:, 6])
        require(np.allclose(lamps, clip["lights"][i], rtol=0, atol=0.00002), f"light {i}")
    # Verify the four animated labels against the projected waist positions.
    hud = player.HudCompositor(player.HUD_JSON, 1920, 1080)
    for frame in range(319, 347):
        hud.seek(frame)
        anchors = author.project_operator_anchors(frame / clip["hz"])
        for tag, label in zip(("op1", "op4", "op3", "op2"), ("MIRANDA", "VOLCANO", "KIRA-07", "MR-K")):
            text = next(n for n in hud.state if n[6] == label)
            group = hud.state[text[7]]
            ax, ay, _ = anchors[tag]
            require(
                group[4] > 0.99 and abs(group[0] + 130 - ax) < 15 and group[1] > ay,
                f"misplaced name {label} frame {frame}",
            )
    print(f"Verified {clip['frames']} stage samples, thirteen hard cuts, limb lengths and label positions.")


def media(path, start, reference, cinema=False):
    info = json.loads(
        subprocess.check_output(
            ["ffprobe", "-v", "error", "-show_streams", "-show_chapters", "-of", "json", str(path)]
        )
    )
    (video,) = [s for s in info["streams"] if s["codec_type"] == "video"]
    (sound,) = [s for s in info["streams"] if s["codec_type"] == "audio"]
    n = (SAMPLES - start) // 800
    require(
        (
            video["width"],
            video["height"],
            video["r_frame_rate"],
            video["codec_name"],
            int(video["nb_frames"]),
            video["pix_fmt"],
        )
        == (1920 * (1 + cinema), 1080 * (1 + cinema), "60/1", "h264", n, "yuv420p"),
        f"video stream in {path.name}",
    )
    require(
        sound["codec_name"] == "aac"
        and int(sound["sample_rate"]) == 48000
        and int(sound["channels"]) == 2
        and abs(float(sound["duration"]) - n / 60) < 0.001,
        f"audio stream in {path.name}",
    )
    expected = player.chapters_for(bool(start))
    if start:
        require(
            len(expected) == 7 and expected[0][0] == 0 and expected[1][0] == INTRO_SAMPLES / 48000,
            "compact opening chapters",
        )
    chapters = info["chapters"]
    require(
        len(chapters) == len(expected)
        and all(
            abs(float(c["start_time"]) - a) < 0.002 and c["tags"]["title"] == b
            for (a, b), c in zip(expected, chapters)
        ),
        "chapter mismatch",
    )
    raw = subprocess.check_output(
        ["ffmpeg", "-v", "error", "-xerror", "-i", str(path), "-map", "0:a:0", "-f", "s16le", "-"]
    )
    target = compact_mix(reference) if start else reference
    if start:
        require(
            np.array_equal(target[: INTRO_SAMPLES - BLEND], reference[: INTRO_SAMPLES - BLEND])
            and np.array_equal(target[INTRO_SAMPLES + BLEND :], reference[RESUME_SAMPLES + BLEND :]),
            "wrong compact audio",
        )
        require(np.std(target[INTRO_SAMPLES - 600 : INTRO_SAMPLES + 600]) > 150, "hole in compact crossfade")
    decoded = np.frombuffer(raw, "<i2").reshape(-1, 2)[: len(target)]
    require(decoded.shape == target.shape, "short audio")
    corr = min(np.corrcoef(a, b)[0, 1] for a, b in zip(target.T, decoded.T))
    require(corr > 0.97, f"audio differs from stereo master, correlation {corr}")
    # Decode every frame and compare the two cuts over their common range.
    raw = subprocess.check_output(
        [
            "ffmpeg",
            "-v",
            "error",
            "-xerror",
            "-i",
            str(path),
            "-map",
            "0:v:0",
            "-vf",
            "scale=160:90",
            "-pix_fmt",
            "gray",
            "-f",
            "rawvideo",
            "-",
        ]
    )
    gray = np.frombuffer(raw, "u1").reshape(-1, 90, 160)
    require(len(gray) == n, f"decode failed {path.name}")
    if cinema:
        require(gray[0].std() > 5 and gray[0].mean() > 115, "cinema must open on the clouds")
    else:
        require(gray[0].std() < 1 and gray[0].mean() < 20, "uncovered first frame")
    flash = round(HANDOFF * 60) - start // 800
    require(gray[flash].mean() > 190 and gray[flash].std() < 2, "uncovered return frame")
    print(
        f"{path.name}: {len(gray)} frames at 60 Hz, {len(chapters)} chapters, "
        f"audio corr {corr:.5f}, duration {float(video['duration']):.6f}s"
    )
    return gray


def check_impact():
    """Prove that the short cut contains identical AVC packets in display order."""
    from match_edit import audio, detect, luma

    short = ROOT / "preview" / "NtfDrop_Impact_4K.mp4"
    long = ROOT / "preview" / "NtfDrop_Cinema_4K.mp4"

    def packets(path):
        values = json.loads(
            subprocess.check_output(
                [
                    "ffprobe",
                    "-v",
                    "error",
                    "-select_streams",
                    "v:0",
                    "-show_packets",
                    "-show_data_hash",
                    "sha256",
                    "-show_entries",
                    "packet=pts_time,data_hash",
                    "-of",
                    "json",
                    str(path),
                ]
            )
        )["packets"]
        return sorted((round(float(p["pts_time"]) * 60), p["data_hash"]) for p in values)

    short_hashes = packets(short)
    require([a for a, _ in short_hashes] == list(range(288)), "4K opening frame order")
    require(short_hashes == packets(long)[:288], "4K opening AVC mismatch")
    require(detect(luma(short)) == [60, 123, 189], "4K opening cuts")
    streams = json.loads(
        subprocess.check_output(["ffprobe", "-v", "error", "-show_streams", "-of", "json", str(short)])
    )["streams"]
    require(
        len(streams) == 2 and all(abs(float(s["duration"]) - 4.8) < 0.00001 for s in streams),
        "4K opening duration",
    )
    decoded = audio(short)
    master = wavfile.read(player.WAV_PATH)[1]
    n = round(4.6 * 48000)
    require(
        min(np.corrcoef(c, d)[0, 1] for c, d in zip(decoded[:n].T, master[:n].T)) > 0.997,
        "4K opening soundtrack",
    )
    require(float(np.std(decoded[-400:])) < 0.02, "4K opening fade")
    print("4K opening verified: same 288 AVC packets as master, exact A/V duration, timed fade.")


def check_primitive_view(pcm, wide=False):
    from match_edit import detect, luma

    path = ROOT / "preview" / ("NtfDrop_Wide.mp4" if wide else "NtfDrop_Stage.mp4")
    streams = json.loads(
        subprocess.check_output(["ffprobe", "-v", "error", "-show_streams", "-of", "json", str(path)])
    )["streams"]
    video, sound = streams
    require(
        video["width"] == 1920
        and video["height"] == 1080
        and video["r_frame_rate"] == "60/1"
        and int(video["nb_frames"]) == 1323,
        "primitive stream",
    )
    require(
        int(sound["sample_rate"]) == 48000
        and int(sound["channels"]) == 1
        and abs(float(sound["duration"]) - 22.05) < 0.001,
        "mono stream",
    )
    raw = subprocess.check_output(
        ["ffmpeg", "-nostdin", "-v", "error", "-xerror", "-i", str(path), "-vn", "-f", "f32le", "-"]
    )
    decoded = np.frombuffer(raw, "<f4")[:SAMPLES]
    corr = np.corrcoef(pcm, decoded)[0, 1]
    require(len(decoded) == SAMPLES and corr > 0.99, "mono mix differs")
    values = luma(path)
    require(len(values) == 1323 and detect(values) == [60, 123, 189], "stage timing")
    difference = np.abs(np.diff(values[:192].astype("f4"), axis=0)).mean(axis=(1, 2))
    for f in [60, 123, 171, 175, 179, 186, 189]:
        require(difference[f - 1] > 8, f"missing primitive jump at {f}")
    for f in [172, 173, 174, 176, 178, 180, 181, 182, 187, 188]:
        require(difference[f - 1] < 0.5, f"unwanted interpolation at {f}")
    require(values[1302].mean() > 190 and values[1302].std() < 2, "primitive return mask")
    print(f"{path.name}: 1323 frames, 7 immediate changes and 10 holds checked, mono corr {corr:.6f}.")


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--movies", action="store_true")
    p.add_argument("--cinema", action="store_true", help="also validate the optional 4K master")
    p.add_argument("--stage-view", action="store_true", help="verify the optional raw geometry movie")
    p.add_argument("--wide", action="store_true", help="verify the wide-angle raw geometry movie")
    p.add_argument("--impact", action="store_true", help="check the clean 4K opening")
    args = p.parse_args()
    stages()
    pcm = np.fromfile(player.PCM_PATH, "<i2")
    require(len(pcm) == SAMPLES and not pcm[[0, -1]].any(), "PCM splice / duration")
    if args.impact:
        check_impact()
    if args.stage_view:
        check_primitive_view(pcm)
    if args.wide:
        check_primitive_view(pcm, wide=True)
    if args.movies or args.cinema:
        rate, reference = wavfile.read(player.WAV_PATH)
        require(rate == 48000 and np.array_equal(pcm, np.rint(reference.mean(axis=1))), "mono fold-down")
        full = media(ROOT / "preview" / "NtfDrop_Preview.mp4", 0, reference)
        compact = media(ROOT / "preview" / "NtfDrop_Compact.mp4", SKIP_SAMPLES, reference)
        # Copying H.264 packets can include a few frames after the trim due to
        # decode order. Verify the exact excerpt, including the very last frame.
        opening = ROOT / "preview" / "NtfDrop_Approach.mp4"
        tracks = json.loads(
            subprocess.check_output(["ffprobe", "-v", "error", "-show_streams", "-of", "json", str(opening)])
        )["streams"]
        require(
            len(tracks) == 2 and all(abs(float(t["duration"]) - 4.80) < 0.0001 for t in tracks),
            "opening A/V length",
        )
        excerpt = subprocess.check_output(
            [
                "ffmpeg",
                "-v",
                "error",
                "-xerror",
                "-i",
                str(opening),
                "-an",
                "-vf",
                "scale=160:90",
                "-pix_fmt",
                "gray",
                "-f",
                "rawvideo",
                "-",
            ]
        )
        require(excerpt == full[:288].tobytes(), "opening clip differs from first 288 frames")
        print("Opening excerpt verified: 288 frames and 4.80 seconds of audio.")
        # Both edits share the attack. Skip the short cut's different blackout.
        error = np.concatenate(
            [
                np.abs(full[:196].astype(np.int16) - compact[:196]),
                np.abs(full[530:].astype(np.int16) - compact[210:]),
            ]
        ).mean(axis=(1, 2))
        require(len(error) == 989 and error.max() < 1.75, f"cuts out of sync {error.max()}")
        films = [full, compact]
        if args.cinema:
            master = media(ROOT / "preview" / "NtfDrop_Cinema_4K.mp4", 0, reference, cinema=True)
            films.append(master)
            # Bypass the initial seating mask and skip hint in the upper right.
            delta = np.abs(master[3:, 10:, :].astype("i2") - full[3:, 10:, :]).mean(axis=(1, 2))
            require(np.percentile(delta, 99) < 5.0 and delta.max() < 10.0, f"master drift {delta.max()}")
            print(f"4K framing check: {len(delta)} frames, maximum mean luma error {delta.max():.3f}/255.")
        for clip in films:
            require(clip[187].std() > 12 and clip[189].mean() < 15 and clip[189].std() < 2, "nose blackout")
            require(
                clip[58].mean() > 155 and clip[64].mean() > 145 and clip[126].mean() > 120,
                "cloud deck exposure",
            )
            require(clip[195].mean() < 18, "compact transition is uncovered")
        require(full[204].mean() < 18 and full[238].std() > 5 and compact[209].std() > 6, "cabin reveal")
        require(full[1092].mean() > 225 and full[1092].std() < 3, "unmasked chase transfer")
        print(f"All {len(error)} shared frames aligned, max per-frame mean luma error {error.max():.3f}/255.")


if __name__ == "__main__":
    main()
