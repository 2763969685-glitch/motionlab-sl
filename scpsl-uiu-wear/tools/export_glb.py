"""Export a rigid, poseable model. Usage: python export_glb.py source.json target.glb"""

import argparse
import json
import math
from pathlib import Path
import re
import struct


def vector(obj, key):
    v = obj.get(key)
    if not (isinstance(v, list) and len(v) == 3 and
            all(type(x) in (int, float) and abs(x) <= 3.4e38 for x in v)):
        raise ValueError(f"{key} must have three finite numbers")
    return v


def translation(obj):
    # Reflect X to change handedness while keeping +Y up and +Z facing front.
    x, y, z = vector(obj, "pos")
    return [-x / 1000, y / 1000, z / 1000]


def rotation(obj):
    # Unity Euler Z-X-Y = qY * qX * qZ. Reflecting X negates Y and Z angles.
    x, y, z = vector(obj, "rot")
    (sx, cx), (sy, cy), (sz, cz) = [
        (math.sin(a), math.cos(a)) for a in map(math.radians, (x/2, -y/2, -z/2))
    ]
    return [cy*sx*cz + sy*cx*sz, sy*cx*cz - cy*sx*sz,
            cy*cx*sz - sy*sx*cz, cy*cx*cz + sy*sx*sz]


def unit_mesh(kind):
    """Centered, unit-diameter primitives with outward winding and split hard edges."""
    points, normals, faces = [], [], []
    if kind == "box":
        for axis in range(3):
            for sign in (-1, 1):
                start = len(points)
                for u, v in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    p = [0, 0, 0]
                    p[axis] = sign / 2
                    p[(axis + 1) % 3] = sign * u / 2
                    p[(axis + 2) % 3] = v / 2
                    points.append(p)
                    normals.append([sign if i == axis else 0 for i in range(3)])
                faces.extend([start + i for i in (0, 1, 2, 0, 2, 3)])
        return points, normals, faces

    segments = 32

    def ring(radius, height, radial, vertical):
        start = len(points)
        count = segments if radius else 1
        for i in range(count):
            angle = math.tau * i / segments
            x, z = math.cos(angle), -math.sin(angle)
            points.append((radius*x/2, height/2, radius*z/2))
            normals.append((radial*x, vertical, radial*z))
        return list(range(start, start + count)) if radius else [start] * segments

    def join(lower, upper):
        for i in range(segments):
            a, b, c, d = lower[i-1], lower[i], upper[i-1], upper[i]
            if a != b:
                faces.extend((a, b, c))
            if c != d:
                faces.extend((b, d, c))

    if kind == "cylinder":
        join(ring(0, -1, 0, -1), ring(1, -1, 0, -1))
        join(ring(1, -1, 1, 0), ring(1, 1, 1, 0))
        join(ring(1, 1, 0, 1), ring(0, 1, 0, 1))
    elif kind == "sphere":
        lower = ring(0, -1, 0, -1)
        for i in range(1, segments // 2):
            angle = math.tau * i / segments
            r, h = math.sin(angle), -math.cos(angle)
            upper = ring(r, h, r, h)
            join(lower, upper)
            lower = upper
        join(lower, ring(0, 1, 0, 1))
    else:
        raise ValueError(f"unsupported shape {kind!r}")
    return points, normals, faces


def linear(channel):
    c = channel / 255
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055)**2.4


def export(model):
    if not isinstance(model, dict) or not isinstance(model.get("name"), str) or not model["name"].strip():
        raise ValueError("expected a named model")
    for key in ("joints", "parts"):
        rows = model.get(key)
        if not isinstance(rows, list) or not rows or not all(isinstance(r, dict) for r in rows):
            raise ValueError(f"{key} must be a nonempty array of objects")

    nodes = [{"name": model["name"]}]
    joints = {}
    for joint in model["joints"]:
        name = joint.get("name")
        if not isinstance(name, str) or not name.strip() or name in joints:
            raise ValueError(f"invalid or duplicate joint name {name!r}")
        joints[name] = len(nodes)
        nodes.append({"name": name, "translation": translation(joint)})

    # Link only after indexing all nodes. Joint order in JSON is unrestricted.
    for i, joint in enumerate(model["joints"], 1):
        parent = joint["parent"]
        if parent is not None and parent not in joints:
            raise ValueError(f"unknown parent {parent!r}")
        nodes[joints.get(parent, 0)].setdefault("children", []).append(i)
    reachable = [0]
    for i in reachable:
        reachable.extend(nodes[i].get("children", []))
    if len(reachable) != len(nodes):
        raise ValueError("cycle in joint hierarchy")

    data = bytearray()
    views, accessors, meshes, materials = [], [], [], []
    shapes, mesh_ids, colors = {}, {}, {}

    def accessor(values, indices=False, bounds=False):
        offset = len(data)
        if indices:
            data.extend(struct.pack(f"<{len(values)}H", *values))
        else:
            for v in values:
                data.extend(struct.pack("<3f", *v))
        view = {"buffer": 0, "byteOffset": offset, "byteLength": len(data) - offset,
                "target": 34963 if indices else 34962}
        data.extend(b"\0" * (-len(data) % 4))
        acc = {"bufferView": len(views), "componentType": 5123 if indices else 5126,
               "count": len(values), "type": "SCALAR" if indices else "VEC3"}
        if bounds:
            acc.update(min=list(map(min, zip(*values))), max=list(map(max, zip(*values))))
        views.append(view)
        accessors.append(acc)
        return len(accessors) - 1

    for i, part in enumerate(model["parts"]):
        bone, kind, color = part["bone"], part["type"], part["color"]
        if bone not in joints:
            raise ValueError(f"parts[{i}] references unknown joint {bone!r}")
        if not isinstance(color, str) or not re.fullmatch("#[0-9a-fA-F]{6}", color):
            raise ValueError(f"parts[{i}] needs a #RRGGBB color")
        color = color.upper()
        size = vector(part, "size")
        if min(size) <= 0:
            raise ValueError(f"parts[{i}] needs positive dimensions")
        if color not in colors:
            colors[color] = len(materials)
            rgb = [linear(c) for c in bytes.fromhex(color[1:])]
            materials.append({"name": color, "pbrMetallicRoughness": {
                "baseColorFactor": rgb + [1], "metallicFactor": 0, "roughnessFactor": 0.85}})
        if kind not in shapes:
            p, n, faces = unit_mesh(kind)
            shapes[kind] = {"attributes": {"POSITION": accessor(p, bounds=True),
                                            "NORMAL": accessor(n)},
                            "indices": accessor(faces, indices=True)}
        key = kind, color
        if key not in mesh_ids:
            mesh_ids[key] = len(meshes)
            primitive = {**shapes[kind], "material": colors[color]}
            meshes.append({"name": f"{kind} {color}", "primitives": [primitive]})
        node = {"name": f"{bone}.{kind}.{i:03}", "mesh": mesh_ids[key],
                "translation": translation(part), "rotation": rotation(part),
                "scale": [v / 1000 for v in size]}
        if "tier" in part:
            node["extras"] = {"tier": part["tier"]}
        nodes[joints[bone]].setdefault("children", []).append(len(nodes))
        nodes.append(node)

    doc = {"asset": {"version": "2.0", "generator": "export_glb.py"},
           "scene": 0, "scenes": [{"name": model["name"], "nodes": [0]}],
           "nodes": nodes, "meshes": meshes, "materials": materials,
           "accessors": accessors, "bufferViews": views, "buffers": [{"byteLength": len(data)}]}
    meta = json.dumps(doc, separators=(",", ":"), allow_nan=False).encode()
    meta += b" " * (-len(meta) % 4)
    header = struct.pack("<4sII", b"glTF", 2, 28 + len(meta) + len(data))
    return (header + struct.pack("<I4s", len(meta), b"JSON") + meta +
            struct.pack("<I4s", len(data), b"BIN\0") + data)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("target", type=Path)
    args = parser.parse_args()
    try:
        if args.source.resolve() == args.target.resolve():
            raise ValueError("source and target must be different files")
        model = json.loads(args.source.read_text(encoding="utf-8-sig"))
        blob = export(model)
        args.target.parent.mkdir(parents=True, exist_ok=True)
        args.target.write_bytes(blob)
    except KeyError as exc:
        parser.error(f"missing required field {exc}")
    except (OSError, ValueError, TypeError, OverflowError, struct.error) as exc:
        parser.error(str(exc))
    print(f"{args.target}: {len(model['joints'])} joints, {len(model['parts'])} parts, {len(blob)} bytes")


if __name__ == "__main__":
    main()
