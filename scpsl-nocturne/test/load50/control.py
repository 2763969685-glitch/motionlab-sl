"""Build a namespaced control from a source checkout. For the local paired benchmark only."""
import subprocess as sp
from pathlib import Path
import os
root=Path(__file__).resolve().parents[2]
folder=root/'work/controlSrc'
revision='f5a95961552f22d19c851e4e93414421b216eec0'
def read(f):
    saved=root/'test/load50/baseline'
    if saved.exists():
        return (saved/f if (saved/f).exists() else root/f).read_bytes()
    return sp.check_output(['git','show',revision+':'+f],cwd=root)
for x in ('src','assets'):
    (folder/x).mkdir(parents=True,exist_ok=True)
for n in ('on','off'):
    f='assets/'+n+'.bin'
    (folder/f).write_bytes(read(f))
# 1.7 predates the independent Vesper housing and dual-plugin selector.
for p in (root/'src').glob('*.cs'):
    if p.name in ('Variant.cs','DiamondHousing.cs'):continue
    f='src/'+p.name
    src=read(f).decode('utf-8').replace('namespace Nocturne','namespace NocturneRef')
    if p.name=='Plugin.cs':
        src=src.replace('"Nocturne"','"NocturneRef"').replace('"nv"','"nvref"').replace('"nocturne"','"nvrefbench"').replace('742071','742072')
    (folder/f).write_text(src,'utf-8')
script=read('build.ps1').decode('utf-8').replace("Build-Library 'Nocturne'","Build-Library 'NocturneRef'")
(folder/'build.ps1').write_text(script,'utf-8')
sp.run(['pwsh','-NoProfile','-File',str(folder/'build.ps1')],cwd=folder,check=True)
