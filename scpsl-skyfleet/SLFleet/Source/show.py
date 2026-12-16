"""Build an offline WebGL hangar and an embeddable detail comparison."""
import re,subprocess,json,base64,concurrent.futures,tempfile
from pathlib import Path
from fleet import root,codes,schems
source=root/'Source'
temp=tempfile.TemporaryDirectory(prefix='skyfleet-')
cache=Path(temp.name)
names=['斩星','幽灵','圣盾','天使','游隼','银翼','天穹','晨曦']
roles=['战斗','机动侦察','防护','支援']
def as_data(p):
    return 'data:image/webp;base64,'+base64.b64encode(p.read_bytes()).decode('ascii')
def encode(p):
    target=cache/((p.parent.name if p.parent.name!='Preview' else '')+p.stem+'.webp')
    if not target.exists() or target.stat().st_mtime<p.stat().st_mtime:
        subprocess.run(['ffmpeg','-loglevel','error','-y','-i',str(p),'-quality','91','-c:v','libwebp',str(target)],check=True)
    return as_data(target)
def parse(path):
    data=[];cost=0
    for b in json.loads(path.read_text())['Blocks']:
        if b['BlockType']!=1:continue
        prop=b['Properties'];kind=prop['PrimitiveType'];cost+={0:768,2:80,3:12}[kind]
        col='#'+bytes(map(int,prop['Color'].split(':')[:3])).hex()
        data.append([kind,col]+[b[a][j] for a in ['Position','Rotation','Scale'] for j in 'xyz'])
    return data,cost
with concurrent.futures.ThreadPoolExecutor(5) as ex:
    list(ex.map(encode,(root/'Preview').glob('*.png')))
items=[];nav=''
for i,k in enumerate(codes):
    suffix=Path(k)/(k+'.json')
    show,faces=parse(schems/suffix)
    low,lc=parse(root/'Lite/ProjectMER/Schematics'/suffix)
    frames={mode:encode(root/'Preview'/(k+'_'+mode+'.png')) for mode in ('hero','top','rear','lite')}
    name=names[i]
    items.append(dict(id=k[3:],name=name,team='基金会' if i<4 else 'GOC',role=roles[i%4],show=show,lite=low,faces=faces,lowFaces=lc,frames=frames))
    nav+=f'<button data-id="{i}"><img src="{frames["hero"]}" alt=""><b>{k[3:]}　{name}</b></button>'
html="""<!DOCTYPE html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>SL 飞行器展厅</title>
<style>*{box-sizing:border-box}body{margin:0;background:#0d151f;color:#eef6ff;font:14px 'Segoe UI','Microsoft YaHei',sans-serif}main{max-width:1240px;margin:auto;padding:18px}
header,nav{display:flex;align-items:center;gap:6px;flex-wrap:wrap}header{justify-content:space-between;gap:14px;margin:0 0 15px}
h1{font-size:21px;font-weight:630;letter-spacing:.04em;margin:0 0 6px}small,p{color:#a9c2d8;font-size:12px}
button{font:inherit;cursor:pointer;background:#192838;border:1px solid #33485d;border-radius:7px;color:#d3e5fa;padding:8px 12px}
button[aria-pressed=true],button:hover,button:focus-visible{background:#23435f;border-color:#93d7ff;color:white}
#stage{height:clamp(310px,49vw,640px);position:relative;border-radius:12px;overflow:hidden;background:radial-gradient(ellipse at 50% 56%,#34495f,#111e2e)}
#picture,canvas{position:absolute;inset:0;width:100%;height:100%;object-fit:contain}canvas{cursor:grab;touch-action:none}canvas:active{cursor:grabbing}
p{text-align:center;margin:12px 0 16px}.list{display:grid;grid-template-columns:repeat(8,minmax(0,1fr));gap:8px}
.list button{padding:0;overflow:hidden}.list img{width:100%;display:block}.list b{font-size:12px;display:block;padding:8px 0;font-weight:530}
@media(max-width:850px){.list{grid-template-columns:repeat(4,minmax(0,1fr))}button{padding:6px 8px;font-size:12px}main{padding:10px}.list b{font-size:11px}}
</style></head><body><main><header><div><h1 id="name">GOC　G01 游隼</h1><small id="count"></small></div><nav>
<button data-view="hero">斜视</button><button data-view="top">俯视</button><button data-view="rear">机尾</button><button data-view="lite">精简版</button><button id="spin">展示版 · 旋转</button></nav></header>
<section id="stage"><img id="picture" src="HERO" alt="游隼"></section><p id="note">SL 原生模型离线渲染</p><section class="list">NAV</section></main>
<script type="application/json" id="data">DATA</script><script>PROGRAM</script></body></html>"""
js=(source/'hangar.min.js').read_text(encoding='utf8')
assert '</script' not in js.lower()
license=(source/'THREE-LICENSE.txt').read_text(encoding='utf8')
def fill(t,values):
    # Substitute the template in one pass so base64 data is never processed as a token.
    return re.sub('|'.join(values), lambda m:values[m[0]],t)
html=fill(html,dict(HERO=items[4]['frames']['hero'],NAV=nav,DATA=json.dumps(items,ensure_ascii=False,separators=(',',':')),PROGRAM='/* '+license+' */\n'+js))
assert html.count('<img ')==9
(root/'Hangar.html').write_text(html,encoding='utf8')
skies=[parse(root/'Local'/'Scenes'/k/(k+'.json'))[0] for k in ['SkyDay','SkyNight']]
weather=(source/'weather.html').read_text(encoding='utf8')
opts=''.join(f'<option value="{i}">{d["id"]}　{d["name"]}</option>' for i,d in enumerate(items))
bundle=(source/'weather.min.js').read_text(encoding='utf8')
model=json.dumps(dict(skies=skies,planes=[d['show'] for d in items]),separators=(',',':'))
(root/'Weather.html').write_text(fill(weather,dict(OPTIONS=opts,ASSETS=model,WEATHER='/* '+license+' */\n'+bundle)),encoding='utf8')
views={key:[as_data(source/('before_'+key+'.webp')),items[4]['frames'][key]] for key in ['hero','top']}
comparison="""<!DOCTYPE html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>游隼机鼻与外翼</title>
<style>*{box-sizing:border-box}body{margin:0;color:var(--foreground,#1e3243);font:14px var(--font-sans,'Microsoft YaHei',sans-serif)}header,nav,figure{display:flex;align-items:center}header{justify-content:space-between;gap:10px;margin-bottom:10px;flex-wrap:wrap}nav{gap:4px}button{border:1px solid var(--border,#8197a8);border-radius:6px;background:transparent;color:inherit;font:inherit;font-size:12px;padding:5px 10px;cursor:pointer}button[aria-pressed=true]{background:var(--secondary,#dee9f3);color:var(--secondary-foreground,#122433);font-weight:600}
section{display:grid;grid-template-columns:1fr 1fr;gap:10px}figure{margin:0;flex-direction:column;align-items:stretch;gap:7px}img{width:100%;border-radius:var(--radius,9px);display:block;aspect-ratio:1072/764}
figcaption{display:flex;align-items:baseline;justify-content:space-between;gap:4px;flex-wrap:wrap}span,small{font-size:12px;color:var(--muted-foreground,#52677c)}small{display:block;margin-top:10px}
@media(max-width:480px){section{gap:6px}figcaption{flex-direction:column}span,small{font-size:11px}}</style></head>
<body><header><strong>GOC　G01 游隼</strong><nav><button aria-pressed="true" data-v="hero">斜视</button><button data-v="top">俯视</button></nav></header>
<section><figure><img id="old" src="ORIGINAL" alt="原版细羽翼"><figcaption><b>原版</b><span>每侧 6 片 · 外翼 18,720 面</span></figcaption></figure>
<figure><img id="current" src="NOW" alt="新版平板翼"><figcaption><b>修订版</b><span>每侧 4 片 · 外翼 192 面</span></figcaption></figure></section>
<small>SL 基础体离线渲染　·　面数按左右外翼合计，不含翼根和尾翼</small>
<script>const frames=VIEWS;const buttons=[...document.querySelectorAll('button')];for(const b of buttons)b.onclick=()=>{const pair=frames[b.dataset.v];document.getElementById('old').src=pair[0];document.getElementById('current').src=pair[1];for(const e of buttons)e.setAttribute('aria-pressed',e===b)}</script></body></html>"""
(root/'G01.html').write_text(fill(comparison,dict(ORIGINAL=views['hero'][0],NOW=views['hero'][1],VIEWS=json.dumps(views))),encoding='utf8')
