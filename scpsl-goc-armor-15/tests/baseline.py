"""Recompute the 1.10 Suit.Update write baseline from unfiltered Fit poses.

This models only the effective writes made after the constructor's initial pose:
for each 20 Hz sample, compare the current socket pose with the last position
and rotation actually written, and update those fields independently. Initial
pose assignment, hidden objects, and creation/spawn/hide packets are excluded.
No network packet sizes are inferred.
"""
from __future__ import annotations

import argparse
from collections import Counter
from dataclasses import dataclass
import csv
import json
import math
from pathlib import Path
import struct
import sys

POSES_PATH = Path(__file__).resolve().with_name("targets.csv")
EXPECTED_COLUMNS = ("time", "name", "x", "y", "z", "qx", "qy", "qz", "qw")
SAMPLE_RATE_HZ = 20
SAMPLE_PERIOD_S = 1.0 / SAMPLE_RATE_HZ
POSITION_SQR_MAGNITUDE_EPS = 1e-6
ROTATION_ABS_DOT_EPS = 0.999993


def f32(value: float) -> float:
    """Round to IEEE-754 binary32, matching UnityEngine float storage."""
    return struct.unpack("!f", struct.pack("!f", value))[0]


POSITION_THRESHOLD = f32(POSITION_SQR_MAGNITUDE_EPS)
ROTATION_THRESHOLD = f32(ROTATION_ABS_DOT_EPS)


@dataclass(frozen=True)
class Pose:
    p: tuple[float, float, float]
    q: tuple[float, float, float, float]


def parse_pose(row: dict[str, str], line_no: int) -> tuple[str, float, Pose]:
    try:
        time = float(row["time"])
        values = [f32(float(row[key])) for key in EXPECTED_COLUMNS[2:]]
    except (TypeError, ValueError) as exc:
        raise ValueError(f"poses.csv line {line_no}: invalid number") from exc
    if not math.isfinite(time) or not all(math.isfinite(value) for value in values):
        raise ValueError(f"poses.csv line {line_no}: non-finite value")
    socket = (row["name"] or "").strip()
    if not socket:
        raise ValueError(f"poses.csv line {line_no}: empty socket name")
    return socket, time, Pose(tuple(values[:3]), tuple(values[3:]))


def load_frames(path: Path) -> tuple[list[float], set[str], dict[float, dict[str, Pose]]]:
    by_time: dict[float, dict[str, Pose]] = {}
    with path.open(encoding="utf-8-sig", newline="") as handle:
        reader = csv.DictReader(handle)
        if tuple(reader.fieldnames or ()) != EXPECTED_COLUMNS:
            raise ValueError(
                f"poses.csv header mismatch: expected {EXPECTED_COLUMNS}, "
                f"got {tuple(reader.fieldnames or ())}"
            )
        for line_no, row in enumerate(reader, start=2):
            if not row or not any((value or "").strip() for value in row.values()):
                continue
            socket, time, pose = parse_pose(row, line_no)
            frame = by_time.setdefault(time, {})
            if socket in frame:
                raise ValueError(f"poses.csv line {line_no}: duplicate {socket} at {time}")
            norm = math.sqrt(sum(value * value for value in pose.q))
            if abs(norm - 1.0) > 1e-4:
                raise ValueError(f"poses.csv line {line_no}: non-unit quaternion norm {norm}")
            frame[socket] = pose

    if not by_time:
        raise ValueError("poses.csv has no pose rows")
    times = sorted(by_time)
    if times[0] != 0.0:
        raise ValueError(f"poses.csv initial time must be 0, got {times[0]}")
    socket_sets = {frozenset(frame) for frame in by_time.values()}
    if len(socket_sets) != 1:
        raise ValueError("poses.csv socket sets differ between frames")
    sockets = set(next(iter(socket_sets)))
    for previous, current in zip(times, times[1:]):
        if not math.isclose(current - previous, SAMPLE_PERIOD_S, rel_tol=0.0, abs_tol=1e-6):
            raise ValueError(
                f"poses.csv spacing at {current}: expected {SAMPLE_PERIOD_S}, "
                f"got {current - previous}"
            )
    return times, sockets, by_time


def sqr_magnitude_delta(a: tuple[float, float, float], b: tuple[float, float, float]) -> float:
    dx, dy, dz = (f32(x - y) for x, y in zip(a, b))
    xx = f32(dx * dx)
    yy = f32(dy * dy)
    zz = f32(dz * dz)
    return f32(f32(xx + yy) + zz)


def abs_quaternion_dot(
    a: tuple[float, float, float, float],
    b: tuple[float, float, float, float],
) -> float:
    products = [f32(x * y) for x, y in zip(a, b)]
    total = f32(products[0] + products[1])
    total = f32(total + products[2])
    total = f32(total + products[3])
    return abs(total)


def simulate(
    times: list[float],
    sockets: set[str],
    frames: dict[float, dict[str, Pose]],
) -> dict:
    ordered_sockets = sorted(sockets)
    initial = frames[times[0]]
    written_p = {socket: initial[socket].p for socket in ordered_sockets}
    written_q = {socket: initial[socket].q for socket in ordered_sockets}

    direct_p: Counter[str] = Counter()
    direct_q: Counter[str] = Counter()
    direct_u: Counter[str] = Counter()
    direct_per_frame: dict[float, list[int]] = {}
    event_details: list[dict] = []

    for time in times[1:]:
        frame_p = frame_q = frame_u = 0
        for socket in ordered_sockets:
            pose = frames[time][socket]
            position_write = (
                sqr_magnitude_delta(written_p[socket], pose.p) > POSITION_THRESHOLD
            )
            rotation_write = (
                abs_quaternion_dot(written_q[socket], pose.q) < ROTATION_THRESHOLD
            )
            if position_write:
                written_p[socket] = pose.p
                direct_p[socket] += 1
                frame_p += 1
            if rotation_write:
                written_q[socket] = pose.q
                direct_q[socket] += 1
                frame_q += 1
            if position_write or rotation_write:
                direct_u[socket] += 1
                frame_u += 1
                event_details.append(
                    {
                        "time": time,
                        "socket": socket,
                        "position_write": position_write,
                        "rotation_write": rotation_write,
                    }
                )
        direct_per_frame[time] = [frame_p, frame_q, frame_u]

    # Recompute every per-socket count and total solely from final event details.
    detail_p: Counter[str] = Counter()
    detail_q: Counter[str] = Counter()
    detail_u: Counter[str] = Counter()
    detail_per_frame = {time: [0, 0, 0] for time in times[1:]}
    for event in event_details:
        time = event["time"]
        socket = event["socket"]
        position_write = event["position_write"]
        rotation_write = event["rotation_write"]
        if time not in detail_per_frame or socket not in sockets:
            raise AssertionError(f"event outside evaluated trajectory: {event}")
        if not position_write and not rotation_write:
            raise AssertionError(f"empty union event: {event}")
        if position_write:
            detail_p[socket] += 1
            detail_per_frame[time][0] += 1
        if rotation_write:
            detail_q[socket] += 1
            detail_per_frame[time][1] += 1
        detail_u[socket] += 1
        detail_per_frame[time][2] += 1

    groups = []
    for socket in ordered_sockets:
        group = {
            "socket": socket,
            "position_writes": direct_p[socket],
            "rotation_writes": direct_q[socket],
            "union_events": direct_u[socket],
        }
        differences = {
            "position_writes": detail_p[socket] - group["position_writes"],
            "rotation_writes": detail_q[socket] - group["rotation_writes"],
            "union_events": detail_u[socket] - group["union_events"],
        }
        assert all(value == 0 for value in differences.values()), (socket, differences)
        group["detail_differences"] = differences
        groups.append(group)

    direct_totals = {
        "position_writes": sum(direct_p.values()),
        "rotation_writes": sum(direct_q.values()),
        "union_events": sum(direct_u.values()),
    }
    detail_totals = {
        "position_writes": sum(detail_p.values()),
        "rotation_writes": sum(detail_q.values()),
        "union_events": sum(detail_u.values()),
    }
    group_totals = {
        key: sum(group[key] for group in groups)
        for key in ("position_writes", "rotation_writes", "union_events")
    }
    total_differences = {
        "detail_minus_groups": {
            key: detail_totals[key] - group_totals[key]
            for key in detail_totals
        },
        "groups_minus_direct": {
            key: group_totals[key] - direct_totals[key]
            for key in direct_totals
        },
    }
    assert all(
        value == 0
        for comparison in total_differences.values()
        for value in comparison.values()
    ), total_differences
    assert len(event_details) == detail_totals["union_events"]

    peaks = {}
    peak_differences = {}
    metric_labels = ("position_writes", "rotation_writes", "union_events")
    for index, label in enumerate(metric_labels):
        maximum = max(values[index] for values in direct_per_frame.values())
        detail_maximum = max(value[index] for value in detail_per_frame.values())
        difference = detail_maximum - maximum
        assert difference == 0, (label, difference)
        peaks[label] = {
            "max_per_frame": maximum,
            "times": [time for time, values in direct_per_frame.items() if values[index] == maximum],
        }
        peak_differences[label] = difference

    return {
        "frames": {
            "total": len(times),
            "evaluated_after_initial": len(times) - 1,
            "initial_time": times[0],
            "last_time": times[-1],
            "samples_per_second": SAMPLE_RATE_HZ,
        },
        "socket_count": len(ordered_sockets),
        "groups": groups,
        "totals": detail_totals,
        "totals_from_groups": group_totals,
        "per_frame_peaks": peaks,
        "verification": {
            "detail_event_count": len(event_details),
            "group_differences": {
                group["socket"]: group["detail_differences"] for group in groups
            },
            "total_differences": total_differences,
            "peak_differences": peak_differences,
            "all_differences_zero": True,
        },
        "event_details": event_details,
    }


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--events",
        action="store_true",
        help="include all final effective-change event details in stdout JSON",
    )
    args = parser.parse_args(argv)

    times, sockets, frames = load_frames(POSES_PATH)
    result = simulate(times, sockets, frames)
    events = result.pop("event_details")
    report = {
        "source": "tests/targets.csv",
        "model": {
            "logic": "Suit.cs 1.10 Update",
            "precision": "float32",
            "position_rule": "sqrMagnitude > 1e-6",
            "rotation_rule": "abs(dot) < 0.999993",
            "fields_updated_independently": True,
            "comparison_baseline": "last actually written P and Q",
        },
        "excluded": ["initial_frame", "hidden", "creation_packets"],
        "packet_bytes_inferred": False,
        **result,
    }
    if args.events:
        report["event_details"] = events
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
