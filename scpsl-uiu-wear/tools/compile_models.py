"""Validate the wearable JSON, bake it into the DLL source and export the same geometry to glTF."""
from pathlib import Path
from collections import Counter
import json, sys
from woodland import joints, KITS
from export_glb import export

TYPES = dict(box="Cube", cylinder="Cylinder", sphere="Sphere")
ROOT = Path(__file__).resolve().parents[1]


def compile_models(output):
    code = ['using UnityEngine;', 'internal sealed partial class Shell {',
            '    void AddUniform(int number) {', '        switch(number) {']
    counts = None
    for k, name in enumerate(KITS, start=1):
        stem = f"UIU-0{k}-{name}"
        model = json.loads((ROOT / "models" / (stem + ".json")).read_text("utf-8-sig"))
        if model["joints"] != joints() or model["name"] != stem:
            raise ValueError(f"Incompatible skeleton or name in {stem}")
        glb = export(model)
        tiers = Counter(p["tier"] for p in model["parts"])
        if set(tiers) != {1,2,3} or tiers[1]!=19 or (counts and counts!=tiers):
            raise ValueError(f"Keep 19 silhouette pieces and identical LOD sizes across kits. {stem} has {tiers}")
        counts = tiers
        (output / (stem + ".glb")).write_bytes(glb)
        code.append(f'        case {k}:')
        for p in model["parts"]:
            dims = p["size"].copy()
            if p["type"] == "cylinder":
                dims[1] /= 2
            args = ",".join(f"{float(n):.8g}f" for n in p["pos"] + dims + p["rot"])
            code.append(f'            Shape("{p["bone"]}",PrimitiveType.{TYPES[p["type"]]},0x{p["color"][1:]},{args},(PartClass){int(p["tier"])});')
        code.append('            return;')
    code += ['        default: throw new System.ArgumentOutOfRangeException(nameof(number));',
             '        }','    }',f'    public const int Budget={13+sum(counts.values())}, CoreCount={32+counts[2]};','}']
    (output / 'Uniform.g.cs').write_text('\n'.join(code)+'\n', encoding='utf-8')


if __name__ == "__main__":
    dest = Path(sys.argv[1])
    dest.mkdir(parents=True, exist_ok=True)
    compile_models(dest)
