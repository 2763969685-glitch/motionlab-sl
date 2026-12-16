"""Bundle the portable UI preview with the shipped art, strings and gate cue."""
import base64, io, json, re, wave
from pathlib import Path

src=Path(__file__).resolve().parent
root=src.parent
def read(path): return (root/path).read_text(encoding='utf-8-sig')
def uri(data,kind='image/webp'):
    return 'data:'+kind+';base64,'+base64.b64encode(data).decode()
def table(path,name):
    row=re.search(r'\b'+name+r'=\{([^}]+)\}',read('Local/'+path))[1]
    return re.findall('"([^"]+)"',row)
def four(row,rain):
    values=re.findall(r'"([^"]+)"',row)
    assert len(values)==5,values
    return [values[0],values[1 if rain else 2],values[3],values[4]]
def copy(i,rain):
    fields={'ability':four(read('Local/Flight/Skills.cs').split('internal static string Ability')[1].split(';')[0],rain)[i%4]}
    for key in ['Effect','Use','Detail']:
        fields[key.lower()]=four(read('Local/AircraftInfo.cs').split('string '+key+'(')[1].split(';')[0],rain)[i%4]
    return fields
labels=table('FleetPreview.cs','labels')
pilots=table('PilotRoster.cs','Names')
calls=table('PilotRoster.cs','Callsigns')
roles=table('Controls.cs','roles')
items=[]
for i,label in enumerate(labels):
    code,name=label.split()
    items.append(dict(code=code,name=name,pilot=pilots[i],call=calls[i],role=roles[i%4],delay=[12,12,16,15][i%4],
                      day=copy(i,False),night=copy(i,True),svg=read('Icons/'+code+'.svg')))
assert len(items)==8
raw=io.BytesIO()
with wave.open(raw,'wb') as f:
    f.setparams((1,2,48000,0,'NONE','NONE'))
    f.writeframes((root/'Local/Voices/gate.pcm').read_bytes())
template=read('Source/gate.html')
for tag,file in [('G','flight_g'),('S','flight_s'),('BAY','Transit07')]:
    template=template.replace('@'+tag+'@',uri((src/(file+'.webp')).read_bytes()))
out=template.replace('@PCM@',uri(raw.getvalue(),'audio/wav')).replace('@DATA@',json.dumps(items,ensure_ascii=False))
(root/'Pilots.html').write_text(out,encoding='utf8')
