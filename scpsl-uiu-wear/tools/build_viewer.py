"""Inline the exported GLB files into a self-contained offline viewer."""
import json, base64
from pathlib import Path
here=Path(__file__).resolve().parent
out=here.parent/"bin"
files=sorted((out/"SL14").glob("UIU-*.glb"))
if len(files)!=4:
    raise ValueError("Build the four SL14 models first")
actors=sorted((out/"cabin").glob("UIU-Cabin-*.glb"))
if len(actors)==4:
    files.extend(actors)
data=[base64.b64encode(p.read_bytes()).decode("ascii") for p in files]
template=(here/"inspect.html").read_text("utf-8")
(out/"UIU-MOOT.html").write_text(template.replace("__ASSETS__",json.dumps(data)),encoding="utf-8")
