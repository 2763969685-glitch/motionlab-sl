#!/usr/bin/env python3
"""Compare two GOC-09 SL15 blocks packages using only the Python standard library.

Only effective pose changes in frames 1..120 are counted for near and far.
The old baseline mode, frame 0/initial rows, creation rows, recolour rows,
and no-op rows are excluded.  Every group and total in traffic.json is
rebuilt from traffic-events.csv, then the two versions are compared per
socket and in total.  The visible single-colour Cube/Cylinder/Capsule records in suit.txt
are validated and grouped by socket as well.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import io
import json
import math
import re
import sys
import zipfile
from collections import Counter, defaultdict
from pathlib import Path

HERE = Path(__file__).resolve().parent
OUT_DIR = HERE.parent / "out"
DEFAULT_OLD = OUT_DIR / "GOC-09-Blocks-SL15-v1.21.0.zip"
if not DEFAULT_OLD.is_file():
    DEFAULT_OLD = Path(__file__).resolve().with_name("baseline-1.21.zip")
DEFAULT_NEW = OUT_DIR / "GOC-09-Blocks-SL15.zip"

MODES = ("near", "far")
METRICS = ("position", "rotation", "union")
FRAME_MIN = 1
FRAME_MAX = 120
REQUIRED_EVENT_FIELDS = ("mode", "frame", "name", "position", "rotation")
REQUIRED_MEMBERS = ("tests/traffic-events.csv", "tests/traffic.json", "suit.txt")
HEX_COLOUR = re.compile(r"^[0-9A-Fa-f]{6}$")


class ComparisonError(AssertionError):
    """A package is internally inconsistent or versions disagree."""


def fail(message: str) -> None:
    raise ComparisonError(message)


def file_sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def require_counts(value: object, label: str) -> list[int]:
    if not isinstance(value, list) or len(value) != len(METRICS):
        fail(f"{label}: expected a 3-item list, got {value!r}")
    result: list[int] = []
    for item in value:
        if isinstance(item, bool) or not isinstance(item, int) or item < 0:
            fail(f"{label}: counts must be non-negative integers, got {value!r}")
        result.append(item)
    return result


def read_events(archive: zipfile.ZipFile, label: str) -> tuple[list[dict], dict[str, int]]:
    excluded: Counter[str] = Counter()
    events: list[dict] = []
    seen: set[tuple[str, int, str]] = set()

    with archive.open("tests/traffic-events.csv") as raw:
        text = io.TextIOWrapper(raw, encoding="utf-8-sig", newline="")
        reader = csv.DictReader(text)
        if reader.fieldnames is None:
            fail(f"{label}: traffic-events.csv has no header")
        missing = [name for name in REQUIRED_EVENT_FIELDS if name not in reader.fieldnames]
        if missing:
            fail(f"{label}: traffic-events.csv missing columns {missing}")

        for line_no, row in enumerate(reader, start=2):
            if row is None or not any((value or "").strip() for value in row.values()):
                continue

            mode = (row.get("mode") or "").strip()
            if mode not in MODES:
                excluded[f"mode:{mode or '<empty>'}"] += 1
                continue

            frame_raw = (row.get("frame") or "").strip()
            try:
                frame = int(frame_raw)
            except ValueError:
                fail(f"{label}: traffic-events.csv line {line_no}: bad frame {frame_raw!r}")
            if not (FRAME_MIN <= frame <= FRAME_MAX):
                excluded[f"frame:{frame}"] += 1
                continue

            name = (row.get("name") or "").strip()
            if not name:
                fail(f"{label}: traffic-events.csv line {line_no}: empty socket name")

            position_raw = (row.get("position") or "").strip()
            rotation_raw = (row.get("rotation") or "").strip()
            try:
                position = int(position_raw)
                rotation = int(rotation_raw)
            except ValueError:
                fail(
                    f"{label}: traffic-events.csv line {line_no}: "
                    f"bad position/rotation {position_raw!r}/{rotation_raw!r}"
                )
            if position not in (0, 1) or rotation not in (0, 1):
                fail(
                    f"{label}: traffic-events.csv line {line_no}: "
                    f"position/rotation must be 0 or 1, got {position}/{rotation}"
                )
            if not (position or rotation):
                excluded["non_effective"] += 1
                continue

            key = (mode, frame, name)
            if key in seen:
                fail(f"{label}: duplicate effective event {key}")
            seen.add(key)
            events.append(
                {
                    "mode": mode,
                    "frame": frame,
                    "name": name,
                    "position": position,
                    "rotation": rotation,
                }
            )

    return events, dict(sorted(excluded.items()))


def parse_suit(text: str, label: str) -> dict:
    line_numbers: dict[str, list[int]] = defaultdict(list)
    colours: dict[str, Counter[str]] = defaultdict(Counter)
    all_colours: set[str] = set()
    total_parts = 0

    for line_no, raw_line in enumerate(text.splitlines(), start=1):
        line = raw_line.strip()
        if not line:
            continue
        fields = line.split("|")
        if len(fields) != 13:
            fail(f"{label}: suit.txt line {line_no}: expected 13 fields, got {len(fields)}")
        socket = fields[0].strip()
        if not socket:
            fail(f"{label}: suit.txt line {line_no}: empty socket")
        try:
            values = [float(field) for field in fields[1:11]]
        except ValueError:
            fail(f"{label}: suit.txt line {line_no}: non-numeric transform or size")
        if not all(math.isfinite(value) for value in values):
            fail(f"{label}: suit.txt line {line_no}: non-finite transform or size")
        quaternion = values[3:7]
        norm = math.sqrt(sum(value * value for value in quaternion))
        if abs(norm - 1.0) > 1e-3:
            fail(f"{label}: suit.txt line {line_no}: non-unit quaternion norm {norm}")
        dimensions = values[7:10]
        if any(value <= 0.0 for value in dimensions):
            fail(f"{label}: suit.txt line {line_no}: non-positive dimensions {dimensions}")

        colour = fields[11].strip().upper()
        if not HEX_COLOUR.fullmatch(colour):
            fail(f"{label}: suit.txt line {line_no}: bad RGB colour {fields[11]!r}")
        shape = fields[12].strip()
        if shape not in ("Cube","Cylinder","Capsule"):
            fail(f"{label}: suit.txt line {line_no}: visible shape must be Cube, Cylinder or Capsule, got {shape!r}")

        line_numbers[socket].append(line_no)
        colours[socket][colour] += 1
        all_colours.add(colour)
        total_parts += 1

    if not total_parts:
        fail(f"{label}: suit.txt has no visible records")

    groups: dict[str, dict] = {}
    for socket in sorted(line_numbers):
        colour_counts = dict(sorted(colours[socket].items()))
        parts = len(line_numbers[socket])
        if sum(colour_counts.values()) != parts:
            fail(f"{label}: suit.txt colour counts differ from parts for {socket}")
        groups[socket] = {
            "parts": parts,
            "colours": colour_counts,
            "lines": line_numbers[socket],
        }

    totals = {
        "parts": total_parts,
        "sockets": len(groups),
        "distinct_colours": len(all_colours),
    }
    if sum(group["parts"] for group in groups.values()) != totals["parts"]:
        fail(f"{label}: suit.txt grouped part total mismatch")
    return {
        "single_colour_visible_primitive": True,
        "groups": groups,
        "totals": totals,
        "excluded": ["hidden_parents", "creation_records", "recolour_records"],
    }


def load_package(label: str, path: Path) -> dict:
    if not path.is_file():
        fail(f"{label}: archive not found: {path}")
    with zipfile.ZipFile(path) as archive:
        bad = archive.testzip()
        if bad is not None:
            fail(f"{label}: corrupt zip member {bad}")
        names = set(archive.namelist())
        missing = [member for member in REQUIRED_MEMBERS if member not in names]
        if missing:
            fail(f"{label}: archive {path.name} missing members {missing}")

        events, excluded = read_events(archive, label)
        try:
            traffic_raw = archive.read("tests/traffic.json").decode("utf-8-sig")
            suit_raw = archive.read("suit.txt").decode("utf-8-sig")
        except UnicodeDecodeError as exc:
            fail(f"{label}: archive text member is not valid UTF-8: {exc}")

    try:
        traffic = json.loads(traffic_raw)
    except json.JSONDecodeError as exc:
        fail(f"{label}: invalid tests/traffic.json: {exc}")
    if not isinstance(traffic, dict):
        fail(f"{label}: traffic.json root must be an object")

    modes: dict[str, dict] = {}
    for mode in MODES:
        metadata = traffic.get(mode)
        if not isinstance(metadata, dict):
            fail(f"{label}: traffic.json missing mode {mode!r}")
        declared_groups = metadata.get("groups")
        if not isinstance(declared_groups, dict) or not declared_groups:
            fail(f"{label}: traffic.json {mode}.groups must be a non-empty object")
        groups = {
            name: require_counts(values, f"{label} traffic.json {mode}.groups[{name!r}]")
            for name, values in declared_groups.items()
        }
        declared_totals = require_counts(
            metadata.get("totals"), f"{label} traffic.json {mode}.totals"
        )
        declared_group_sums = [
            sum(values[index] for values in groups.values()) for index in range(3)
        ]
        if declared_totals != declared_group_sums:
            fail(
                f"{label}: traffic.json {mode} totals {declared_totals} "
                f"!= its own group sums {declared_group_sums}"
            )

        recomputed = {name: [0, 0, 0] for name in groups}
        per_frame: Counter[int] = Counter()
        mode_events: list[dict] = []
        for event in events:
            if event["mode"] != mode:
                continue
            name = event["name"]
            if name not in recomputed:
                fail(
                    f"{label}: effective event socket {name!r} in mode {mode} "
                    "is absent from traffic.json groups"
                )
            counts = recomputed[name]
            counts[0] += event["position"]
            counts[1] += event["rotation"]
            counts[2] += 1
            per_frame[event["frame"]] += 1
            mode_events.append(
                {
                    "frame": event["frame"],
                    "name": name,
                    "position": event["position"],
                    "rotation": event["rotation"],
                }
            )

        mode_events.sort(key=lambda item: (item["frame"], item["name"]))
        for name in sorted(recomputed):
            if recomputed[name] != groups[name]:
                fail(
                    f"{label}: {mode} socket {name} recomputed {recomputed[name]} "
                    f"!= traffic.json {groups[name]}"
                )
        totals = [sum(values[index] for values in recomputed.values()) for index in range(3)]
        if totals != declared_totals:
            fail(
                f"{label}: {mode} recomputed totals {totals} "
                f"!= traffic.json totals {declared_totals}"
            )
        peak = max(per_frame.values(), default=0)
        if "peak" in metadata and metadata["peak"] != peak:
            fail(
                f"{label}: {mode} recomputed peak {peak} "
                f"!= traffic.json peak {metadata['peak']!r}"
            )

        modes[mode] = {
            "groups": recomputed,
            "totals": totals,
            "peak": peak,
            "effective_events": len(mode_events),
            "events": mode_events,
        }

    suit = parse_suit(suit_raw, label)
    return {
        "archive": str(path),
        "sha256": file_sha256(path),
        "excluded_event_rows": excluded,
        "modes": modes,
        "suit": suit,
    }


def compare_group_maps(
    old_groups: dict[str, list[int]],
    new_groups: dict[str, list[int]],
    label: str,
) -> tuple[dict[str, dict], list[str], list[str]]:
    old_names = set(old_groups)
    new_names = set(new_groups)
    removed = sorted(old_names - new_names)
    added = sorted(new_names - old_names)
    rows: dict[str, dict] = {}
    for name in sorted(old_names | new_names):
        old_values = old_groups.get(name, [0, 0, 0])
        new_values = new_groups.get(name, [0, 0, 0])
        delta = [new_values[index] - old_values[index] for index in range(3)]
        rows[name] = {"old": old_values, "new": new_values, "delta": delta}

    old_total = [sum(old_groups.get(name, [0, 0, 0])[i] for name in rows) for i in range(3)]
    new_total = [sum(new_groups.get(name, [0, 0, 0])[i] for name in rows) for i in range(3)]
    summed_delta = [sum(rows[name]["delta"][i] for name in rows) for i in range(3)]
    if summed_delta != [new_total[i] - old_total[i] for i in range(3)]:
        fail(f"{label}: sum of socket deltas differs from total delta")
    return rows, removed, added


def compare_suit(old_suit: dict, new_suit: dict) -> dict:
    old_groups = old_suit["groups"]
    new_groups = new_suit["groups"]
    old_names = set(old_groups)
    new_names = set(new_groups)
    removed = sorted(old_names - new_names)
    added = sorted(new_names - old_names)
    groups: dict[str, dict] = {}
    for socket in sorted(old_names | new_names):
        old_group = old_groups.get(socket, {"parts": 0, "colours": {}})
        new_group = new_groups.get(socket, {"parts": 0, "colours": {}})
        old_colours = old_group["colours"]
        new_colours = new_group["colours"]
        colour_rows = {
            colour: {
                "old": old_colours.get(colour, 0),
                "new": new_colours.get(colour, 0),
                "delta": new_colours.get(colour, 0) - old_colours.get(colour, 0),
            }
            for colour in sorted(set(old_colours) | set(new_colours))
        }
        groups[socket] = {
            "old_parts": old_group["parts"],
            "new_parts": new_group["parts"],
            "delta_parts": new_group["parts"] - old_group["parts"],
            "colours": colour_rows,
        }

    old_total = old_suit["totals"]
    new_total = new_suit["totals"]
    delta = {
        key: new_total[key] - old_total[key]
        for key in ("parts", "sockets", "distinct_colours")
    }
    if delta["parts"] != sum(row["delta_parts"] for row in groups.values()):
        fail("suit.txt grouped part delta differs from total part delta")
    if delta["sockets"] != len(new_names) - len(old_names):
        fail("suit.txt socket delta mismatch")
    all_old_colours = set().union(*(group["colours"] for group in old_groups.values()))
    all_new_colours = set().union(*(group["colours"] for group in new_groups.values()))
    if delta["distinct_colours"] != len(all_new_colours) - len(all_old_colours):
        fail("suit.txt distinct colour delta mismatch")

    return {
        "groups": groups,
        "removed_sockets": removed,
        "added_sockets": added,
        "totals": {"old": old_total, "new": new_total, "delta": delta},
    }


def build_comparison(old: dict, new: dict) -> dict:
    modes: dict[str, dict] = {}
    for mode in MODES:
        old_mode = old["modes"][mode]
        new_mode = new["modes"][mode]
        groups, removed, added = compare_group_maps(
            old_mode["groups"], new_mode["groups"], f"mode {mode}"
        )
        old_totals = old_mode["totals"]
        new_totals = new_mode["totals"]
        delta = [new_totals[index] - old_totals[index] for index in range(3)]
        grouped_delta = [
            sum(row["delta"][index] for row in groups.values()) for index in range(3)
        ]
        if delta != grouped_delta:
            fail(f"mode {mode}: total delta {delta} != grouped delta {grouped_delta}")
        modes[mode] = {
            "groups": groups,
            "removed_sockets": removed,
            "added_sockets": added,
            "totals": {"old": old_totals, "new": new_totals, "delta": delta},
        }
    return {
        "delta_definition": "new minus old; missing socket on one side counts as [0, 0, 0]",
        "modes": modes,
        "suit": compare_suit(old["suit"], new["suit"]),
    }


def verify_from_effective_events(versions: dict, comparison: dict) -> None:
    """Recompute every group/total and every delta from emitted event details."""
    for side in ("old", "new"):
        version = versions[side]
        for mode in MODES:
            entry = version["modes"][mode]
            groups = {name: [0, 0, 0] for name in entry["groups"]}
            per_frame: Counter[int] = Counter()
            seen: set[tuple[int, str]] = set()
            for event in entry["events"]:
                frame = event["frame"]
                name = event["name"]
                position = event["position"]
                rotation = event["rotation"]
                if not (FRAME_MIN <= frame <= FRAME_MAX):
                    fail(f"verify {side}/{mode}: frame {frame} outside 1..120")
                if position not in (0, 1) or rotation not in (0, 1):
                    fail(f"verify {side}/{mode}: invalid flags {event}")
                if not (position or rotation):
                    fail(f"verify {side}/{mode}: non-effective event {event}")
                if name not in groups:
                    fail(f"verify {side}/{mode}: unknown socket {name!r}")
                key = (frame, name)
                if key in seen:
                    fail(f"verify {side}/{mode}: duplicate event {key}")
                seen.add(key)
                groups[name][0] += position
                groups[name][1] += rotation
                groups[name][2] += 1
                per_frame[frame] += 1

            if groups != entry["groups"]:
                fail(f"verify {side}/{mode}: event details do not reproduce groups")
            totals = [
                sum(values[index] for values in groups.values()) for index in range(3)
            ]
            if totals != entry["totals"]:
                fail(f"verify {side}/{mode}: event details do not reproduce totals")
            if len(entry["events"]) != entry["effective_events"]:
                fail(f"verify {side}/{mode}: effective_events count mismatch")
            if max(per_frame.values(), default=0) != entry["peak"]:
                fail(f"verify {side}/{mode}: peak mismatch from event details")

    for mode in MODES:
        cmp_mode = comparison["modes"][mode]
        old_groups = versions["old"]["modes"][mode]["groups"]
        new_groups = versions["new"]["modes"][mode]["groups"]
        expected_sockets = set(old_groups) | set(new_groups)
        if set(cmp_mode["groups"]) != expected_sockets:
            fail(f"verify {mode}: comparison socket set mismatch")
        for socket, row in cmp_mode["groups"].items():
            old_values = old_groups.get(socket, [0, 0, 0])
            new_values = new_groups.get(socket, [0, 0, 0])
            expected = {
                "old": old_values,
                "new": new_values,
                "delta": [new_values[i] - old_values[i] for i in range(3)],
            }
            if row != expected:
                fail(f"verify {mode}/{socket}: comparison row mismatch")
        for side, totals in (
            ("old", versions["old"]["modes"][mode]["totals"]),
            ("new", versions["new"]["modes"][mode]["totals"]),
        ):
            if cmp_mode["totals"][side] != totals:
                fail(f"verify {mode}: comparison {side} total mismatch")
        expected_totals = [
            cmp_mode["totals"]["new"][i] - cmp_mode["totals"]["old"][i]
            for i in range(3)
        ]
        if cmp_mode["totals"]["delta"] != expected_totals:
            fail(f"verify {mode}: comparison total delta mismatch")
        summed_delta = [
            sum(row["delta"][i] for row in cmp_mode["groups"].values())
            for i in range(3)
        ]
        if summed_delta != expected_totals:
            fail(f"verify {mode}: summed socket delta != total delta")

    # Suit groups are also checked from their emitted grouped detail.
    for side in ("old", "new"):
        suit = versions[side]["suit"]
        for socket, group in suit["groups"].items():
            if group["parts"] != len(group["lines"]):
                fail(f"verify suit {side}/{socket}: part count mismatch")
            if group["parts"] != sum(group["colours"].values()):
                fail(f"verify suit {side}/{socket}: colour count mismatch")
        if sum(group["parts"] for group in suit["groups"].values()) != suit["totals"]["parts"]:
            fail(f"verify suit {side}: total part mismatch")
        if len(suit["groups"]) != suit["totals"]["sockets"]:
            fail(f"verify suit {side}: socket count mismatch")
    suit_cmp = comparison["suit"]
    for socket, row in suit_cmp["groups"].items():
        old_parts = versions["old"]["suit"]["groups"].get(socket, {"parts": 0})["parts"]
        new_parts = versions["new"]["suit"]["groups"].get(socket, {"parts": 0})["parts"]
        if (row["old_parts"], row["new_parts"], row["delta_parts"]) != (
            old_parts,
            new_parts,
            new_parts - old_parts,
        ):
            fail(f"verify suit comparison {socket}: part counts mismatch")
    if suit_cmp["totals"]["delta"]["parts"] != sum(
        row["delta_parts"] for row in suit_cmp["groups"].values()
    ):
        fail("verify suit comparison: total part delta mismatch")


def public_version(version: dict, include_events: bool) -> dict:
    modes: dict[str, dict] = {}
    for mode in MODES:
        entry = version["modes"][mode]
        payload = {
            "groups": entry["groups"],
            "totals": entry["totals"],
            "peak": entry["peak"],
            "effective_events": entry["effective_events"],
        }
        if include_events:
            payload["events"] = entry["events"]
        modes[mode] = payload
    return {
        "archive": version["archive"],
        "sha256": version["sha256"],
        "excluded_event_rows": version["excluded_event_rows"],
        "modes": modes,
        "suit": version["suit"],
    }


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--old", type=Path, default=DEFAULT_OLD, help="archived older zip")
    parser.add_argument("--new", type=Path, default=DEFAULT_NEW, help="newer zip")
    parser.add_argument(
        "--events",
        action="store_true",
        help="include every valid frame 1..120 effective event in JSON output",
    )
    args = parser.parse_args(argv)

    old = load_package("old", args.old)
    new = load_package("new", args.new)
    servers = {"old": old, "new": new}
    comparison = build_comparison(old, new)
    verify_from_effective_events(servers, comparison)

    report = {
        "schema": "goc09-compare-versions/1",
        "archives": {"old": str(args.old), "new": str(args.new)},
        "filter": {
            "modes": list(MODES),
            "frames": [FRAME_MIN, FRAME_MAX],
            "effective": "position == 1 or rotation == 1",
            "excluded": ["old", "initial_frame", "creation", "recolour", "no_op"],
        },
        "versions": {
            side: public_version(servers[side], args.events) for side in ("old", "new")
        },
        "comparison": comparison,
        "checks": {
            "traffic_json_groups_and_totals_match_events": True,
            "deltas_recomputed_from_effective_events": True,
            "suit_single_colour_visible_primitive_groups_valid": True,
        },
    }
    print(json.dumps(report, ensure_ascii=True, indent=2))
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except ComparisonError as exc:
        print(f"COMPARE FAILED: {exc}", file=sys.stderr)
        sys.exit(1)
