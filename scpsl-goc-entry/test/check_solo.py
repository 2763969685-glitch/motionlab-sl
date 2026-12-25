from pathlib import Path
import csv, json, hashlib
from collections import Counter

def rows(p):
    with p.open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))

def verify(root):
    directory=root/"results"/"screen"
    show=json.loads((directory/"show.json").read_text("utf8"))
    capture=json.loads((directory/"capture.json").read_text("utf8"))
    camera=rows(directory/"capture-times.csv")
    assert capture["submittedFrames"]==len(camera)==capture["observed"]+capture["excluded"]
    assert all((0<=float(r["relative_s"])<50.0)==bool(int(r["included"])) for r in camera)
    assert sum(int(r["included"]) for r in camera)==capture["observed"]
    assert all(float(i["relative_s"])<float(j["relative_s"]) for i,j in zip(camera,camera[1:]))
    assert capture["encodedFrames"]>=capture["start"]+capture["fps"]*50 and capture["fps"] in (30,60)
    track,=rows(directory/"projection.csv")
    assert int(track["retained"])==int(track["projected"])==int(track["released"])>0
    assert int(track["panels"])>0 and int(track["unrestored"])==0
    data=rows(directory/"objects.csv")
    scenarios=rows(directory/"scenes.csv")
    assert [int(s["stage"]) for s in scenarios]==[4,5,6,0,1,2,3]
    assert [int(r["sequence"]) for r in data]==list(range(1,len(data)+1))
    for s in scenarios:
        group=[o for o in data if o["stage"]==s["stage"]]
        assert [int(r["index"]) for r in group]==list(range(1,len(group)+1))
        assert len(group)==int(s["total"])==int(s["geometry"])+int(s["lights"])
        assert sum(o["shape"]=="Light" for o in group)==int(s["lights"])
    for k in ("total","geometry","lights"):
        assert sum(int(s[k]) for s in scenarios)==show[k]
    life=rows(directory/"lifetime.csv")
    total=live=peak=0
    for e in life:
        change=int(e["change"])
        live+=change
        total+=max(0,change)
        peak=max(peak,live)
        assert live==int(e['live'])>=0
    assert peak==show["peak"] and live==show["live"]==0 and total==show["total"]==len(data)<=2000
    air=rows(directory/"airframes.csv")
    assert [r['stage'] for r in air]==['6','1']
    assert all(int(r["fixed"])+int(r["door"])==int(r["total"])==show["hull"] for r in air)
    assert 0==int(air[0]['reused'])<int(air[1]['reused'])==int(air[1]['total'])
    for model in air:
        assert int(model['reused'])+int(model['new'])==int(model['total'])
        assert int(model['new'])<=int(next(sc for sc in scenarios if sc['stage']==model['stage'])['geometry'])
    fleet=root/"results"/"fleet"
    if (fleet/"objects.csv").exists():
        a=Counter((r['stage'],r['shape']) for r in data)
        b=Counter((r['stage'],r['shape']) for r in rows(fleet/'objects.csv') if r['run']=='after')
        assert a==b
    print(f'OK: {len(data)} objects, {peak} concurrent, {show["hull"]} airframe, {capture["observed"]} captured samples')

if __name__=="__main__":
    if not __debug__:
        raise RuntimeError("Run without -O to enable verification")
    verify(Path(__file__).resolve().parents[1])
