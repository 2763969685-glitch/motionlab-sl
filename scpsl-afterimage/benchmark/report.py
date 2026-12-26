"""Offline A/B audit. Python 3.10+, no external dependencies."""
from pathlib import Path
import csv
import sys
from decimal import Decimal

BASE = Path(__file__).resolve().parent
RAW = Path(sys.argv[1]) if len(sys.argv)>1 else BASE / 'raw'
OUT = Path(sys.argv[2]) if len(sys.argv)>2 else BASE
OUT.mkdir(parents=True, exist_ok=True)
names={'blue':'九尾狐','green':'混沌分裂者'}
tags=[f'{team}_{v}' for team in names for v in ('old','new')]
labels={'messages':'文字提示数','hintBytes':'文字提示字节','sentPackets':'全服发包数','sentBytes':'全服发送字节'}
fields=['label','seq','elapsedMs','type','bytes','count','totalBytes']

def require(ok,msg):
    if not ok:
        raise ValueError(msg)

def read(path):
    with path.open(encoding='utf-8-sig',newline='') as f:
        return list(csv.DictReader(f,delimiter='\t'))

def save(name,rows,columns=None):
    file=OUT/name
    with file.open('w',newline='',encoding='utf-8') as f:
        w=csv.DictWriter(f,fieldnames=columns or list(rows[0]),delimiter='\t',lineterminator='\n')
        w.writeheader()
        w.writerows(rows)
    actual=read(file)
    require(actual==[{k:str(v) for k,v in row.items()} for row in rows],name+' readback')
    return actual

detail=[]
excluded=[]
summaries={}
for tag in tags:
    rows=read(RAW/f'aimeter_{tag}_hints.tsv')
    records=read(RAW/f'aimeter_{tag}_summary.tsv')
    require(len(records)==1 and records[0]['label']==tag,tag+' summary')
    s=summaries[tag]=records[0]
    require(len(rows)==int(s['events']) and rows,tag+' events')
    last=Decimal('0')
    for i,r in enumerate(rows,1):
        require(r['label']==tag and int(r['seq'])==i,tag+' sequence')
        ts=Decimal(r['elapsedMs'])
        require(last<=ts<=Decimal(s['elapsedMs']),tag+' timing')
        last=ts
        require(int(r['bytes'])>0 and int(r['count'])>0 and int(r['bytes'])*int(r['count'])==int(r['totalBytes']),tag+' bytes')
        if r['type']=='TextHint':
            require(int(r['count'])==1,tag+' unexpected recipient count')
            detail.append(r)
        else:
            excluded.append(r)
    require(sum(int(r['count']) for r in rows)==int(s['recipients']),tag+' sends')
    require(sum(int(r['totalBytes']) for r in rows)==int(s['hintBytes']),tag+' hint total')
    for field in ('Bytes','Packets'):
        delta=int(s['stop'+field])-int(s['start'+field])
        require(delta==int(s['sent'+field]) and delta>0,tag+' '+field)

valid=save('messages.tsv',detail,fields)
dropped=save('excluded.tsv',excluded,fields)
results=[]
for tag in tags:
    selected=[r for r in valid if r['label']==tag]
    s=summaries[tag]
    times=[float(x['elapsedMs']) for x in selected]
    require(len(selected)>1,tag+' empty')
    results.append(dict(label=tag,messages=sum(int(r['count']) for r in selected),
        hintBytes=sum(int(r['bytes'])*int(r['count']) for r in selected),
        maxHintBytes=max(int(r['bytes']) for r in selected),
        maxGapMs=round(max(y-x for x,y in zip(times,times[1:])),3),
        windowMs=s['elapsedMs'],sentPackets=int(s['sentPackets']),sentBytes=int(s['sentBytes'])))
w={r['label']:r for r in save('windows.tsv',results)}
changes=[]
for group in ('blue','green','both'):
    teams=list(names) if group=='both' else [group]
    for k in labels:
        before,after=[sum(int(w[t+'_'+v][k]) for t in teams) for v in ('old','new')]
        changes.append(dict(team=group,metric=k,before=before,after=after,saved=before-after,
                            reduction=f'{100*(before-after)/before:.1f}%'))
diff=save('changes.tsv',changes)

# Independently recompute from the published detail and the original counters.
audit={}
for tag in tags:
    raw=read(RAW/f'aimeter_{tag}_hints.tsv')
    final=[r for r in read(OUT/'messages.tsv') if r['label']==tag]
    others=[r for r in dropped if r['label']==tag]
    require(final==[r for r in raw if r['type']=='TextHint'],tag+' included rows')
    require(others==[r for r in raw if r['type']!='TextHint'],tag+' excluded rows')
    s=summaries[tag]
    a=audit[tag]=dict(messages=len(final),hintBytes=sum(int(r['totalBytes']) for r in final),
        sentPackets=int(s['stopPackets'])-int(s['startPackets']),sentBytes=int(s['stopBytes'])-int(s['startBytes']))
    require(a['hintBytes']==int(s['hintBytes'])-sum(int(r['totalBytes']) for r in others),tag+' reconciliation')
    require(all(a[k]==int(w[tag][k]) for k in labels),tag+' group readback')
for r in diff:
    teams=list(names) if r['team']=='both' else [r['team']]
    old,new=[sum(audit[t+'_'+v][r['metric']] for t in teams) for v in ('old','new')]
    require((old,new,old-new)==tuple(int(r[x]) for x in ('before','after','saved')),'delta '+str(r))
    require(r['reduction']==f'{100*(old-new)/old:.1f}%',r['metric']+' percent')
for key in labels:
    by=[r for r in diff if r['metric']==key]
    require(all(int(by[0][c])+int(by[1][c])==int(by[2][c]) for c in ('before','after','saved')),key+' combined')
print((OUT/'windows.tsv').read_text(encoding='utf-8'))
print((OUT/'changes.tsv').read_text(encoding='utf-8'))

text=['# 余像 1.1.0 · 离线客户端实测','',
      '同一局使用一个中文图形客户端。九尾狐中士和混沌步枪兵各测两个版本，每种组合各一次。九尾狐先测 1.0，混沌先测 1.1。每段按相同路线转向和移动，测量从触发前开始，至动画退场后结束。','',
      '## 每次入场的文字提示','',
      '| 阵营 | 版本 | 消息数 | 消息字节 | 单条最大字节 | 最大间隔（毫秒） |',
      '|---|---|---:|---:|---:|---:|']
for tag,r in w.items():
    team,v=tag.split('_')
    text.append('| {} | {} | {} | {:,} | {:,} | {:.1f} |'.format(names[team],{'old':'1.0','new':'1.1'}[v],r['messages'],int(r['hintBytes']),int(r['maxHintBytes']),float(r['maxGapMs'])))
text+=['',f'Mirror 在打包后记录 HintMessage，每条字节数乘以发送对象数。有效明细只保留 TextHint，共 {len(valid)} 条。其他类型单列，共 {len(dropped)} 条。计数覆盖窗口内所有同类消息，无法按来源插件过滤。发送端计数不能证明客户端收到了每一条。','',
       '## 测试服整体出站','',
       '| 阵营 | 版本 | 窗口（秒） | 发包数 | 字节数 | 平均 KiB/s |',
       '|---|---|---:|---:|---:|---:|']
for tag,r in w.items():
    team,v=tag.split('_')
    seconds=float(r['windowMs'])/1000
    text.append('| {} | {} | {:.3f} | {} | {:,} | {:.2f} |'.format(names[team],{'old':'1.0','new':'1.1'}[v],seconds,r['sentPackets'],int(r['sentBytes']),int(r['sentBytes'])/1024/seconds))
text+=['','LiteNetLib 全局计数取停止值减启动值。包含游戏状态同步、确认和重发等流量。消息可能分片或合并，发包数和消息数的定义不同。只测了一局，不能直接外推多人峰值。','',
       '## 两个阵营各播放一次的合计','',
       '| 指标 | 1.0 | 1.1 | 减少 | 降幅 |','|---|---:|---:|---:|---:|']
for d in diff:
    if d['team']=='both':
        text.append('| {} | {:,} | {:,} | {:,} | {} |'.format(labels[d['metric']],int(d['before']),int(d['after']),int(d['saved']),d['reduction']))
text+=['','运行 python report.py 从 [原始记录](raw/) 复算。程序回读 [有效明细](messages.tsv)、[排除明细](excluded.tsv)、[分组汇总](windows.tsv) 与 [差额](changes.tsv)，检查收件数、各段字节数、计数器差值和总计。需要 Python 3.10 或更新版本。','']
(OUT/'README.md').write_text('\n'.join(text),encoding='utf-8')
