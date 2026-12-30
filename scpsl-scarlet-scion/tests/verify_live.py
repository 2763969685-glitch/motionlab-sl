"""Native mix QA. The reference OGG is only used for comparison, never for muxing."""
from pathlib import Path
import json,csv,sys,subprocess as sp
import numpy as np
from scipy.signal import correlate
run,out,original=map(Path,sys.argv[1:4])
out.mkdir(parents=True,exist_ok=True)
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
r=read(run/'result.json')
assert r['passed'] and r['loadSummary']['errors']==0
events=[json.loads(s) for s in (run/'server-commands.jsonl').read_text(encoding='utf-8-sig').splitlines() if s.strip()]
start,=[e for e in events if 'BSSTART canopy' in str(e.get('reply'))]
done,=[e for e in events if 'BSDONE completed' in str(e.get('reply'))]
print(start['reply'],done['reply'])
assert ('mode=rings' if out.name=='Red' else 'mode=streams') in start['reply']
assert 'target=0.335,300.000,-41.530' in start['reply'] and 'bgm=on' in start['reply']
receipt,=list(run.glob('mod-input-*/actions-*/video.json'))
v=read(receipt)
print('capture',*[v[k] for k in ('submittedFrames','encodedFrames','blackFrames','droppedFrames','duplicateFrames','error')])
assert not v['error'] and not v['blackFrames'] and not v['droppedFrames']
path,=[Path(f) for f in r['clips'] if 'actions-' in Path(f).name]
def bytes_out(*args):return sp.check_output(['ffmpeg','-nostdin','-v','error','-xerror',*args,'-'])
def audio(p):return np.frombuffer(bytes_out('-i',p,'-map','0:a:0','-vn','-ar','12000','-ac','1','-f','f32le'),'<f4').astype(float)
def info(p):return json.loads(sp.check_output(['ffprobe','-v','error','-show_entries','stream=width,height,channels,sample_rate,codec_name,duration,nb_frames','-of','json',p]))['streams']
print('raw',path.name,info(path))
# Find the actual flash on the deck using native image brightness.
rgb=np.frombuffer(bytes_out('-ss','131','-i',path,'-vf','scale=320:180,format=rgb24','-frames:v','108','-f','rawvideo'),'uint8').reshape(-1,180,320,3)
series=rgb[:,30:150,125:195].mean((1,2,3))
idx=int(np.argmax(np.diff(series)))+1
assert series[idx]-series[idx-1]>3,(idx,series)
t0=11+idx/30
print('trim',t0,'length 120.8s')
dst=out/'ScarletScion-Live.mp4'
if '--recheck' not in sys.argv:
    sp.run(['ffmpeg','-nostdin','-v','error','-xerror','-y','-ss',str(t0),'-i',path,'-t','120.8','-map','0:v:0','-map','0:a:0',
        '-c:v','libx264','-crf','15','-preset','veryfast','-threads','5','-pix_fmt','yuv420p',
        '-c:a','aac','-b:a','224k','-movflags','+faststart',dst],check=True)
    sp.run(['ffmpeg','-nostdin','-v','error','-xerror','-i',dst,'-f','null','-'],check=True)
meta=info(dst)
print('delivered',meta)
assert len(meta)==2 and int(meta[0]['nb_frames'])==3624 and abs(float(meta[1]['duration'])-120.8)<.04
reference=audio(original)
mix=audio(dst)
print('native peak',20*np.log10(np.max(abs(mix))),'dBFS')
def match(start):
    hz=12000
    a=round((7.60+start)*hz)
    b=round(start*hz)
    width=round(.8*hz)
    length=2*hz
    original=reference[a:a+length]
    clip=mix[b-width:b+width+length]
    original=original-original.mean()
    values=correlate(clip,original,'valid',method='fft')
    energy=np.r_[0,np.cumsum(clip**2)]
    values/=np.sqrt(np.maximum(1e-10,energy[length:]-energy[:-length])*np.dot(original,original))
    where=int(np.argmax(np.abs(values)))
    return dict(start_s=start,length_s=2,delay_ms=round(1000*(where-width)/hz,2),
        correlation=round(float(values[where]),5),mix_rms_dB=round(10*np.log10(max(1e-10,np.mean(clip[where:where+length]**2))),2))
samples=[match(z) for z in range(1,119,2)]
with (out/'audio-check.csv').open('w',encoding='utf-8-sig',newline='') as fp:
    w=csv.DictWriter(fp,fieldnames=list(samples[0]));w.writeheader();w.writerows(samples)
with (out/'audio-check.csv').open(encoding='utf-8-sig') as fp:check=list(csv.DictReader(fp))
assert len(samples)==len(check) and all({k:float(v) for k,v in r.items()}==x for r,x in zip(check,samples))
scores=[abs(float(r['correlation'])) for r in check]
good=[float(x['delay_ms']) for x in check if abs(float(x['correlation']))>.2]
print('matched',len(good),'of',len(check),'median correlation',round(float(np.median(scores)),3),'delay ms',np.percentile(good,[0,50,100]) if good else 'no match')
print('example',samples[5],samples[32],samples[-1])
summary=dict(start=start['reply'],end=done['reply'],trim_s=t0,audio_source='native',raw_frames=v['encodedFrames'],repeats=v['duplicateFrames'],dropped=v['droppedFrames'],black=v['blackFrames'],matches=len(good),windows=len(check),median_correlation=round(float(np.median(scores)),3),median_delay_ms=float(np.median(good)) if good else None)
(out/'test.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf8')
assert len(good)>=45 and np.median(scores)>.35 and abs(np.median(good))<260
