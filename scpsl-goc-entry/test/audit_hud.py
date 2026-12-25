"""Reconcile the native HUD event log against the exact cue text in Dispatch.cs."""
import re,csv,json
from pathlib import Path
from itertools import groupby
def check(t,name,save=False):
 r=t/'results'/name
 lines=re.findall(r'new Transmission\([.\df]+,[.\df]+,"([^"]+)"', (t/'src/Dispatch.cs').read_text('utf-8-sig'))
 assert len(lines)==8
 def rows(n):
  with (r/n).open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))
 data=rows('dispatch-real.csv')
 elapsed=[int(d['ms']) for d in data]
 assert all(a<b for a,b in zip(elapsed,elapsed[1:])) and elapsed[-1]<=48500
 keys=[(int(i),int(d['ms'])) for d in data for i in [d['cue']] if int(i)>=0]
 exported=[]
 assert sorted(set(i//32 for i,m in keys))==list(range(len(lines)))
 for j,line in enumerate(lines):
  seen=[(i%32,m) for i,m in keys if i//32==j]
  steps=[(n,next(g)[1]) for n,g in groupby(seen,lambda x:x[0])]
  assert [n for n,m in steps]==[n for n,g in enumerate(line) if g!=' '],(line,steps)
  exported.append(dict(cue=j+1,text=line,glyphs=len(steps),first_ms=1500+steps[0][1],full_ms=1500+steps[-1][1],hints=len(seen)))
 if save:
  with (r/'orders.csv').open('w',newline='',encoding='utf-8-sig') as f:
   writer=csv.DictWriter(f,fieldnames=exported[0]);writer.writeheader();writer.writerows(exported)
 assert rows('orders.csv')==[{k:str(v) for k,v in row.items()} for row in exported]
 counts=json.loads((r/'adaptive.json').read_text('utf8'))
 assert len(data)==counts['hintsPerSeat']
 assert sum(int(x['bytes']) for x in data)==counts['hudBytesPerSeat']
 if name in ('fleet','repeat'):
  seats=[row for row in rows('seats.csv') if row['run']=='after']
  assert len(seats)==40 and all(int(q['hintWrites'])==len(data) for q in seats)
 print(name,len(lines),'orders,',sum(int(x['glyphs']) for x in rows('orders.csv')),'glyphs,',len(data),'native HUD writes/seat')
if __name__=='__main__':
 if not __debug__: raise RuntimeError('Run with assertions')
 for name in ('screen','fleet','repeat'):check(Path(__file__).resolve().parents[1],name)

