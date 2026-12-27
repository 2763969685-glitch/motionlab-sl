"""Local release. Explicit allow list excludes games, test DLLs, captures and all music."""
import hashlib, sys, zipfile
from pathlib import Path

base=Path(__file__).resolve().parents[1]
out=base.parent/"release"
out.mkdir(exist_ok=True)
core={'README.md':base/'README.md'}
models={'UIU-MOOT.html':base/'bin/UIU-MOOT.html'}
for p in sorted((base/'bin/SL14').glob('UIU-*.glb')):
    models['Models/'+p.name]=p
for p in sorted((base/'models').glob('UIU-*.json')):
    models['Models/'+p.name]=p

def pack(name,files):
    data={k:p.read_bytes() for k,p in sorted(files.items())}
    checks=''.join(f'{hashlib.sha256(v).hexdigest()}  {k}\n' for k,v in data.items())
    data['SHA256SUMS.txt']=checks.encode()
    target=out/('UIU-Wear-1.0-'+name+'.zip')
    with zipfile.ZipFile(target,'w') as z:
        for k,v in data.items():
            info=zipfile.ZipInfo(k,(2026,12,27,0,0,0))
            z.writestr(info,v,compress_type=zipfile.ZIP_DEFLATED,compresslevel=9)
    with zipfile.ZipFile(target) as z:
        assert z.testzip() is None and set(z.namelist())==set(data)
        for row in z.read('SHA256SUMS.txt').decode().splitlines():
            sha,k=row.split('  ',1)
            assert hashlib.sha256(z.read(k)).hexdigest()==sha
        assert all('uiufit.dll' not in k.lower() for k in z.namelist())
    print(target.name, len(data),target.stat().st_size,hashlib.sha256(target.read_bytes()).hexdigest())

actors={'Cabin/'+p.name:p for p in (base/'bin/cabin').glob('*') if p.suffix in ('.glb','.csv')}
assert len(actors)==5
pack('Cabin', {**core,**actors})
pack('Models', {**core,**models,**actors})
full={**core,**models,**actors}
for label in ('SL14','SL15'):
    plugin=base/'bin'/label/'UiuWear.dll'
    pack(label,{**core,'UiuWear.dll':plugin})
    full[label+'/UiuWear.dll']=plugin
    full['Tests/'+label+'-distance.csv']=plugin.with_name('distance.csv')
for pattern in ['src/*.cs','tools/*.py','tools/*.html','models/*.json','tests/*.cs','tests/*.py','tests/*.ps1','build.ps1','README.md']:
    for p in base.glob(pattern):
        full['Source/'+p.relative_to(base).as_posix()]=p
for name in ['rig-parts.csv','rig-summary.csv']:
    full['Tests/'+name]=base/'bin'/name
pack('Kit',full)
if len(sys.argv)>1:
    report=Path(sys.argv[1])
    for p in report.iterdir():
        if p.suffix in ('.csv','.md','.mp4','.png','.txt','.glb') and p.is_file():
            full['Demo/'+p.name]=p
    pack('Full',full)
