"""Recompute all reported rates and percent differences from exported per-client counters."""
from pathlib import Path
from collections import defaultdict,Counter
import csv,sys,math,json
def read(p):
 with p.open(encoding="utf-8-sig",newline="") as f:return list(csv.DictReader(f))
def check(folder,save=False):
 def same(x,y):assert math.isclose(float(x),float(y),rel_tol=1.e-8,abs_tol=1.e-5),(x,y)
 def table(n,lines):
  p=folder/n
  if save:
   with p.open('w',encoding='utf-8-sig',newline='') as f:
    w=csv.DictWriter(f,fieldnames=list(lines[0]));w.writeheader();w.writerows(lines)
  assert read(p)==[{k:str(v)for k,v in x.items()}for x in lines]
 def rate(path,run):
  values=defaultdict(dict)
  for row in read(path):
   if row['run']!=run:continue
   k=int(row['relative_ticks']);cid=int(row['client'])
   assert cid not in values[k]
   values[k][cid]=int(row['sentBytes']),int(row['sentPackets'])
  allc={}
  for t,v in sorted(values.items()):
   assert set(v.keys())==set(range(1,41))
   allc[t]=[sum(u[i]for u in v.values())for i in range(2)]
  def point(tm):
   tick=round(tm*1e7)
   a=max(t for t in allc if t<=tick);b=min(t for t in allc if t>=tick)
   if a==b:return allc[a]
   return [v+(u-v)*(tick-a)/(b-a)for v,u in zip(allc[a],allc[b])]
  def interval(a,b):
   x,y=(end-start for start,end in zip(point(a),point(b)))
   return x/(1024*(b-a)),y/(b-a)
  return (*interval(34.32,39.65),*interval(0,48.5))
 data=[]
 labels=['1.7','1.8','1.9-1','1.9-2']
 for i,label in enumerate(labels):
  f=folder/('repeat'if i==3 else 'fleet')
  run='before' if i<2 else 'after'
  vals=rate(folder/'reference17.csv' if i==0 else f/'net-samples.csv',run)
  if i:
   for j,n in enumerate(['net-scenes','net-totals']):
    item=next(r for r in read(f/(n+'.csv'))if r['run']==run and r['client']=='all' and r.get('stage','1')=='1')
    same(vals[2*j],item['KiB_s']);same(vals[2*j+1],item['pps'])
  else:
   rec=read(f/'release-rates.csv')[0]
   same(vals[0],rec['KiB_s']);same(vals[1],rec['pps'])
  data.append(dict(version=label,release_KiB_s=vals[0],release_pps=vals[1],show_KiB_s=vals[2],show_pps=vals[3]))
  if i:
   d=next(r for r in read(f/'show.csv') if r['run']==run)
   data[-1].update(work_ms=float(d['showWorkMs']),created=int(d['created']),peak=int(d['peak']))
  else:
   d=read(folder/'reference17-show.csv')[0]
   data[-1].update(work_ms=float(d['showWorkMs']),created=int(d['created']),peak=int(d['peak']))
 table('comparison.csv',data)
 detail=read(folder/'comparison.csv');comp=[]
 for key in list(detail[0])[1:]:
  b,c,x,y=[float(d[key])for d in detail];m=(x+y)/2
  comp.append(dict(metric=key,mean_19=m,delta_18=m-c,pct_18=100*(m-c)/c,delta_17=m-b,pct_17=100*(m-b)/b))
 table('changes.csv',comp)
 print('Comparison checked',[(r['metric'],round(r['mean_19'],2),round(r['pct_18'],2))for r in comp])
 for n in ('fleet','repeat'):
  parts=read(folder/n/'peer-transport.csv')
  for field in ('before','after'):
   src=[r for r in parts if r['run']==field]
   assert len(src)==39
   expected=next(int(r['created'])for r in read(folder/n/'show.csv') if r['run']==field)
   assert all(int(r['spawnMessages'])==expected for r in src)
  d=read(folder/n/'dispatch-real.csv')
  assert all(int(q['queued'])>=0 and int(q['bytes'])>=1 for q in d)
if __name__=='__main__':
 if not __debug__:raise RuntimeError("Run without -O")
 check(Path(__file__).resolve().parents[1]/'results')

