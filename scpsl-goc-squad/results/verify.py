from pathlib import Path
import csv, math
root=Path(__file__).resolve().parent
def rows(file):
    with (root/file).open(encoding="utf-8-sig",newline="") as data:
        return list(csv.DictReader(data))
def evaluate(samples):
    assert len(samples)==176 and list(range(176))==[int(row["frame"]) for row in samples]
    theta=[float(row["angle"]) if row["angle"] else None for row in samples]
    valid=[value for value in theta if value is not None]
    delta=sorted(abs(x-y) for x,y in zip(theta,theta[1:]) if x is not None and y is not None)
    return dict(frames=len(valid),missing=len(theta)-len(valid),intervals=len(delta),
                p95=round(delta[math.ceil(.95*len(delta))-1],3),peak=round(max(delta),3),
                over30=sum(1 for change in delta if change>30),span=round(max(valid)-min(valid),2))
def verify():
    g=rows('angles.csv')
    table=rows('walk.csv')
    assert len(g)==5*176 and len(table)==5 and len(set(t['take'] for t in table))==5
    total=0
    for row in table:
        selected=[x for x in g if x['take']==row['take']]
        values=evaluate(selected)
        for k,x in values.items():
            assert float(row[k])==x,(row,k,x)
        total+=values['intervals']
    assert total==sum(int(x['intervals']) for x in table)
    assert [(r['take'],r['rate'])for r in table]==[('local','32'),('control','140'),('faster','36'),('softer','24'),('public','32')]
    print('Matched',len(table),'clips,',total,'adjacent-frame pairs')

    assert total==875 and all(int(x["missing"])==0 for x in table)
    ref,release=table[1],table[-1]
    assert int(ref['over30'])-int(release['over30'])==18
    print("Public minus control, peak degrees",round(float(release['peak'])-float(ref['peak']),3))

stages=['close','armed','apart','walk','sprint','plain']
def rates(g):
 c={k:sum(int(r[k])for r in g)for k in ['armorTicks','deliveries','active','armorBytes','ticks','packets','octets','loss']}
 t=c['ticks']/1e7; u=c['armorTicks']/1e7
 return dict(**c,kBps=round(c['octets']/t/1000,4),pps=round(c['packets']/t,4),armor_kBps=round(c['armorBytes']/u/1000,4),armor_per_s=round(c['deliveries']/u,4),active_per_s=round(c['active']/u,4))
def pool(blocks):
 result=[];diffs=[]
 for key in stages+['worn']:
  group=[]
  for v in ['3.9.0','3.9.1']:
   g=[b for b in blocks if b['version']==v and (b['stage']==key or (key=='worn' and b['stage']!='plain'))]
   if not g:continue
   q=dict(version=v,stage=key,**rates(g));result.append(q);group.append(q)
  if len(group)==2:diffs.append(dict(stage=key,**{k:round(group[1][k]-group[0][k],4) for k in ('kBps','pps','armor_kBps','armor_per_s','active_per_s','loss')}))
 return result,diffs

def verify_network():
    trials=rows("trials.csv")
    people=rows("roles.csv")
    assert len(trials)==24 and len(people)==96
    assert len({(t['trial'],t['stage']) for t in trials})==24
    for t in trials:
        g=[x for x in people if all(t[k]==x[k] for k in ('trial','version','stage'))]
        assert sorted(x['player'] for x in g)==list('1234')
        assert all(int(x['jumps'])==(0 if t['stage'] in ('walk','sprint') else 8) for x in g)
    grouped,changes=pool(trials)
    for records,name in [(grouped,"pooled.csv"),(changes,"change.csv")]:
        assert rows(name)==[{k:str(v) for k,v in result.items()} for result in records],name
    assert len(grouped)==14 and len(changes)==7
    for result in grouped:
        g=[x for x in trials if x['version']==result['version'] and
           (x['stage']==result['stage'] or (result['stage']=='worn' and x['stage']!='plain'))]
        assert len(g)==(10 if result['stage']=='worn' else 2)
        for key in ('ticks','packets','octets','loss','deliveries','armorTicks','armorBytes','active'):
            assert result[key]==sum(int(x[key]) for x in g)
    print("Validated",len(trials),"segments,",len(people),"player segments. Worn changes",changes[-1])

def verify_cross():
    raw=rows('cross.csv')
    assert [r['stage'] for r in raw]==['A1','B1','B2','A2','B3','A3','A4','B4']
    assert all(int(r['observed'])==(140 if r['stage'][0]=='A' else 32) for r in raw)
    joints=rows("cross_joints.csv")
    assert len(joints)==32
    assert {(r['stage'],r['actor']) for r in joints}=={(g['stage'],a) for g in raw for a in '1234'}
    assert all(int(r['hips'])==48 and int(r['knees'])==int(r['boots'])==0 for r in joints)
    assert [sum(int(r['hips']) for r in joints if r['stage'][0]==k) for k in 'AB']==[768,768]
    expected=[]
    for stage in [x['stage'] for x in raw]+['A','B']:
        group=[x for x in raw if x['stage'].startswith(stage)]
        def num(k):
            return sum(int(x[k]) for x in group)
        a,b=num('ticks')/1e7,num('udpTicks')/1e7
        expected.append(dict(stage=stage,t=a,udp_s=b,load=round(num('bytes')/a/1000,4),
                       deliveries=round(num('expected')/a,4),udp_kBps=round(num('total')/b/1000,4),
                       pps=round(num('packets')/b,4),loss=num('loss')))
    assert [{k:str(v) for k,v in x.items()} for x in expected]==rows('cross_results.csv')
    a,b=expected[-2:]
    diffs={k:round(float(b[k])-float(a[k]),4) for k in ('load','deliveries','udp_kBps','pps','loss')}
    assert [{k:str(v) for k,v in diffs.items()}]==rows('cross_change.csv')
    print("Alternating walk, B minus A",diffs)
if __name__=='__main__':
    if not __debug__:
        raise RuntimeError('Please run without -O')
    verify()
    verify_network()
    verify_cross()
