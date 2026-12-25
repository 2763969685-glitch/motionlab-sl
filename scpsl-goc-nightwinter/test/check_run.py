"""Check the saved event log, grid trace, first frame and landing for each run."""
import csv
from pathlib import Path
import re
import sys

def table(path):
    with path.open(encoding="utf-8-sig",newline="") as f:
        return list(csv.DictReader(f))

def check(path, beta, stress):
    text = (path / 'status.txt').read_text(encoding="utf-8-sig")
    def field(label,key):
        line = next(r for r in text.splitlines() if label in r)
        return int(re.search(r"\b"+key+r"=(\d+)",line)[1])
    def delay(key):
        return int((path / key).read_text().strip())
    hold = (delay("cue-real")-delay("black-real"))/1e7
    assert abs(hold-2)<.08 and text.count("SHOW begin")==1
    assert text.count("MUSIC complete")==1 and "aborted" not in text and "error" not in text.lower()
    n = 5850 if stress else 15305
    listeners = 0 if beta else 40 if stress else 1
    assert field("MUSIC complete","frames")==n and field("MUSIC complete","skipped")==0
    assert field("MUSIC complete","deliveries")==listeners*n
    assert field("SHOW complete","live")==0 and field("GRID shipped","pending")==0
    assert field("INTRO complete","live")==0 and field("AFTER handoff","remaining")==0
    assert len({field(tag,"net") for tag in ("Projection airframe","Shared airframe","VECTOR at","TAIL at")})==1
    assert field("TAIL at","pod")==field("EJECT at","pod")
    cells, flight = table(path/"cells.csv"),table(path/"timeline.csv")
    assert all(float(b["at"])>float(a["at"]) for a,b in zip(cells,cells[1:]))
    assert all(float(b["t"])>float(a["t"]) for a,b in zip(flight,flight[1:]))
    assert {int(x["shot"]) for x in flight}==set(range(9))
    assert {int(x["caption"]) for x in flight}==set(range(7))
    assert all(int(x["required"])==int(x["served"]) for x in cells)
    for key, logged in [("required","immediate"),("background","background"),("skipped","skipped")]:
        total=sum(int(x[key]).bit_count() for x in cells)
        assert total==field("GRID shipped",logged)
    count=sum(int(x["served"]).bit_count() for x in cells)
    assert count==field("PRIORITY","required")==field("PRIORITY","delivered")==int(flight[-1]["nearWrites"])
    assert bool(field("GRID shipped","simulatedTicks"))==stress
    x,y,z=(-13.5,301.025,-4) if beta else (0,300,-42)
    for k,expected in zip(("podX","podY","podZ","x","y","z"),(x,y+1.555,z,x+1,y+1.18,z-4.33)):
        assert abs(float(flight[-1][k])-expected)<.03, k
    if beta:
        assert "40 clear exits" in text and "Seat 1 " not in text
        points=(path.parent/"landing.tsv").read_text(encoding="utf-8-sig").splitlines()
        assert len(points)==len({tuple(p.split("\t")[:2]) for p in points})==987
        assert all(abs(float(p.split("\t")[2])-y)<.01 for p in points)
    else:
        assert len(re.findall(r"Seat \d+ present=True writes=[1-9]\d* hints=[1-9]\d*",text))==listeners
    print(f"OK {path} | {hold:.4f} s | {count} priority updates | {listeners} listeners | {n} audio frames")

if __name__=="__main__":
    check(Path(sys.argv[1]),"--beta" in sys.argv,"--stress" in sys.argv)
