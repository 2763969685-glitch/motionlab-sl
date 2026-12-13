#!/usr/bin/env python3
"""Build the offline Fog Harbor player from the two C# HUD exports.
Run python3 preview/build.py from the project after exporting obj/frames.json.
The two 21.5 s films with sound go in preview/studio.mp4 and preview/scene.mp4.
"""
import json, math, re
from pathlib import Path

HERE = Path(__file__).resolve().parent
SOURCE = HERE.parent/'obj'/'frames.json'
CALLSIGNS = ['北辰','潮汐','拾陆','远山']

def compile_hud(data):
    width,height,fps,duration = (data[k] for k in ('width','height','fps','duration'))
    if (width,height,duration)!=(1920,1080,21.5) or not 1 <= fps <= 60:
        raise ValueError('Expected a 21.5 second 1920x1080 timeline')
    result=dict(width=width,height=height,fps=fps,duration=duration,names=CALLSIGNS)
    for channel in ('frames','minimal'):
        source=data[channel]
        if len(source)!=round(fps*duration): raise ValueError('Incomplete '+channel)
        compact=[]
        for index,frame in enumerate(source):
            if abs(frame['t']*fps-index)>.001: raise ValueError(f'Unexpected timestamp at {channel} {index}')
            rows=[]
            for layer in frame['layers']:
                x,y,w,h,tint,a,text=(layer[k] for k in ('x','y','w','h','c','alpha','text'))
                align=layer.get('align','center')
                if not (all(math.isfinite(z) for z in (x,y,w,h,a)) and h>0 and 0<=a<=1 and
                        (text or w>0) and align in ('left','center','right') and
                        re.fullmatch('#[a-fA-F0-9]{6}',tint)):
                    raise ValueError(f'Invalid HUD layer {channel} {index} {layer}')
                rows.append([x,y,w,h,tint,a,text,align])
            compact.append(rows)
        result[channel]=compact
    return result

def build():
    data=compile_hud(json.loads(SOURCE.read_text(encoding='utf-8-sig')))
    # This classic script also works via file://. Escape markup in case the packager inlines it.
    payload=json.dumps(data,ensure_ascii=False,separators=(',',':'),allow_nan=False)
    safe=payload.replace('<',r'\u003c').replace('>',r'\u003e').replace('&',r'\u0026')
    (HERE/'frames.js').write_text('window.FOG='+safe+';\n',encoding='utf-8')
    (HERE/'index.html').write_text(PAGE,encoding='utf-8')
    print(f"HUD {data['fps']} Hz, {data['duration']} s, {len(data['frames'])} full and {len(data['minimal'])} minimal frames")

PAGE=r'''<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover">
<meta name="color-scheme" content="dark">
<title>雾港 · 九尾狐小队入场</title>
<style>
:root{color-scheme:dark;--bg:#070a0e;--ink:#ecf4fa;--mute:#94a4b3;--blue:#98d1ff;--border:#26333e;--mono:"SFMono-Regular",Consolas,"Liberation Mono",monospace;--out:cubic-bezier(.16,1,.3,1);--snap:cubic-bezier(.22,1,.36,1)}
*{box-sizing:border-box}
html{background:var(--bg)}
body{margin:0;display:grid;grid-template-columns:minmax(0,1fr);place-items:center;color:var(--ink);background:radial-gradient(ellipse at 50% 16%,#13212f 0,#0a1017 48%,#06090d 96%);font:14px/1.4 -apple-system,BlinkMacSystemFont,"PingFang SC","Microsoft YaHei","Noto Sans CJK SC",system-ui,sans-serif}
body.expanded{overflow:hidden}
[hidden]{display:none!important}
button,input{font:inherit;color:inherit}
button{display:inline-flex;align-items:center;justify-content:center;border:0;background:none;cursor:pointer;gap:7px;padding:0;white-space:nowrap;transition:transform 110ms var(--snap),color 180ms var(--out),background 180ms var(--out)}
button:active{transform:scale(.965)}
button:hover{color:var(--blue)}
button:focus-visible,input:focus-visible,#viewport:focus-visible{outline:2px solid var(--blue);outline-offset:2px}
svg{width:20px;height:20px;display:block;fill:none;stroke:currentColor;stroke-width:1.65;stroke-linejoin:round;stroke-linecap:round;flex:none}
main{position:relative;container-type:inline-size;width:min(95%,1580px);padding:6px 0 10px}
@media(max-height:1040px) and (min-width:1150px){main{width:min(95%,1370px)}}
@media(max-height:890px) and (min-width:1150px){main{width:min(95%,1170px)}}
@media(max-height:790px) and (min-width:1024px){main{width:min(95%,980px)}}
header,.brand,.modes,.transport,.details,.identity,.speeds,.controls,.readout,.caption,.tools,.title-group,.chapter,.names-top{display:flex;align-items:center}
header{height:59px;justify-content:space-between}
.brand{gap:13px}
.brand svg{color:var(--blue);width:38px;height:34px}
h1{font-size:24px;font-weight:670;letter-spacing:.18em;line-height:1.1;margin:0}
.wordmark{color:#aabbca;font:12px var(--mono);letter-spacing:.16em}
.identity{gap:12px;font-size:12px;margin-left:3px;color:#a1b5c4;letter-spacing:.1em}
.identity:before{content:"";height:12px;width:1px;background:#3c5264}
.cuts{display:flex;align-items:center;gap:3px;background:#0a131de0;padding:3px;border:1px solid #2b3a48;border-radius:4px}
.cuts button{color:#93a8bb;height:30px;padding:0 13px;gap:7px;font-size:13px;border-radius:2px}
.cuts button:hover{color:#cee6f8}
.cuts button[aria-pressed=true]{background:#1d3449;color:#cce9ff}
.cuts svg{width:16px;height:16px;stroke-width:1.5}
.modes{position:relative;isolation:isolate;display:grid;grid-template-columns:repeat(3,minmax(0,1fr));height:36px}
.modes:after{content:"";height:2px;background:var(--blue);position:absolute;bottom:0;left:8%;width:17.3333%;transform:translateX(calc(var(--mode,0)*192.30769%));transition:transform 330ms var(--out);pointer-events:none}
.modes button{color:#97a9ba;min-width:88px;height:100%;padding:0 10px;font-size:13px;font-weight:500}
.modes button:is(:hover,[aria-pressed="true"]){color:#c9e7ff}
#viewport{position:relative;isolation:isolate;aspect-ratio:16/9;background:#020406;cursor:pointer;overflow:hidden;box-shadow:0 18px 60px #0003;outline:1px solid #304556;outline-offset:-1px;user-select:none;-webkit-user-select:none;touch-action:manipulation}
#viewport video,#viewport canvas{display:block;position:absolute;inset:0;width:100%;height:100%;pointer-events:none}
#viewport video{background:#03060a;object-fit:contain}
#hud{z-index:1}
#notice{position:absolute;z-index:2;top:50%;left:50%;transform:translate(-50%,-50%);color:#c3dae9;padding:12px 22px;margin:0;text-align:center;background:#07121fea;border:1px solid #334d62;font-size:14px;cursor:default}
#panel{position:relative;z-index:5}
.rail{position:relative}
#seek{display:block;position:relative;z-index:2;width:100%;height:22px;margin:-10px 0 -6px}
input[type=range]{display:block;appearance:none;-webkit-appearance:none;margin:0;padding:0;cursor:pointer;background:none;--bar:linear-gradient(to right,var(--blue) var(--pos,0%),#344454 var(--pos,0%));--thumb:10px}
input[type=range]::-webkit-slider-runnable-track{height:3px;background:var(--bar)}
input[type=range]::-moz-range-track{height:3px;background:var(--bar)}
input[type=range]::-webkit-slider-thumb{appearance:none;-webkit-appearance:none;background:#ddf2ff;width:var(--thumb);height:var(--thumb);border-radius:50%;margin-top:calc((3px - var(--thumb))/2);box-shadow:0 0 0 1px #102335}
input[type=range]::-moz-range-thumb{height:var(--thumb);width:var(--thumb);border:0;border-radius:50%;background:#ddf2ff}
input[type=range]:hover{--thumb:13px}
#chapters{display:grid;width:100%;position:relative}
.chapter{gap:7px;position:relative;justify-content:flex-start;color:#91a2b2;padding:6px 0 5px 10px;min-width:0;font-size:12px;font-weight:450;letter-spacing:.06em}
.chapter:before{position:absolute;top:10px;bottom:8px;left:0;width:1px;content:"";background:#344656}
.chapter[aria-current="step"]{color:#d9eeff}
.chapter[aria-current="step"]:before{background:var(--blue);box-shadow:0 0 7px #7ecdff77}
.chapter[aria-current="step"] .num{color:var(--blue)}
.num{font:10px var(--mono);color:#73889b;letter-spacing:0}
.transport{height:48px;gap:14px}
.controls,.tools,.speeds{gap:6px}
.icon{height:36px;width:36px}
.icon svg{height:20px;width:20px}
#play{color:var(--blue);width:28px;justify-content:flex-start}
#play svg{width:23px;height:23px;stroke:none;fill:currentColor}
#expand{width:29px;justify-content:flex-end}
#volume{height:24px;width:78px;--thumb:8px}
#volume:hover{--thumb:11px}
.readout{gap:8px;white-space:nowrap;font:13px var(--mono);font-variant-numeric:tabular-nums;letter-spacing:.02em}
.readout .dim{color:var(--mute)}
#current{min-width:90px;letter-spacing:.08em;font-size:12px;color:#a6bdcf}
#current:before{content:"";display:inline-block;vertical-align:middle;width:13px;height:1px;background:#455969;margin-right:10px}
.fill{flex:1}
.speeds{gap:3px}
.speeds button{height:30px;min-width:40px;color:#90a4b4;font:12px var(--mono)}
.speeds button[aria-pressed=true],.speeds button:hover{color:var(--blue);background:#8cceff10}
#namesButton{font-size:12px;letter-spacing:.04em;color:#c0d5e5;height:34px;padding:0 8px}
#namesButton:hover,#namesButton[aria-expanded=true]{color:var(--blue)}
#namesButton svg{width:17px;height:17px}
.details{border-top:1px solid var(--border);gap:12px;min-height:48px;justify-content:space-between}
.caption{color:#9bafc0;font-size:12px;line-height:1.55;gap:6px}
.caption svg{width:15px;height:15px;color:#86a9c5}
.caption b{color:#bed2e2;font-weight:500}
code{font:12px var(--mono);white-space:nowrap}
#copy{font-size:12px;color:#c9e3f8;gap:9px;height:33px;border-radius:3px;padding:0 9px;background:#101e2b;border:1px solid #2b465d}
#copy:hover{background:#18344b;border-color:#497798}
#copy svg{width:14px;height:14px}
#copy code{color:#98d1ff;user-select:text}
.pop{position:absolute;z-index:8;right:12px;top:79px;width:min(450px,calc(100% - 20px));background:#0c1722f7;border:1px solid #36536b;padding:17px 19px 16px;box-shadow:0 16px 46px #0008;backdrop-filter:blur(14px);animation:arrive 220ms var(--out)}
.names-top{justify-content:space-between;font-size:14px;font-weight:600;letter-spacing:.05em}
.names-top button{height:24px;width:24px}
.names-top svg{width:17px;height:17px}
#names{display:grid;grid-template-columns:1fr 1fr;gap:10px 18px;margin:8px 0 15px}
#names label{display:flex;gap:8px;align-items:center;border-bottom:1px solid #3e5368;padding:6px 0}
#names label:focus-within{border-color:var(--blue)}
#names input{min-width:0;width:100%;font-size:14px;border:none;background:none;padding:0;outline:0}
#names input::placeholder{color:#8297a9}
#names span{font:12px var(--mono);color:#84b7e1}
.pop-foot{display:flex;gap:14px;font-size:12px;align-items:center;color:var(--mute)}
.pop-foot button{color:var(--blue);margin-left:auto;min-height:26px}
#feedback{position:absolute;z-index:10;bottom:55px;right:3px;margin:0;padding:10px 15px;font-size:12px;max-width:min(440px,95%);background:#0c1b29f7;color:#d9edfa;box-shadow:0 4px 22px #0006;border:1px solid #39566b;animation:arrive .21s var(--out)}
@keyframes arrive{from{opacity:0;transform:translateY(5px)}}
main.full{position:fixed;inset:0;display:grid;place-items:center;width:auto;height:auto;container-type:size;padding:0;background:#000;z-index:99}
main.full #viewport{width:min(100%,177.77778cqh);outline:0}
main.full .details{display:none}
main.full header,main.full #panel{position:absolute;left:0;right:0;padding:0 3.4vw;z-index:6;transition:opacity .22s var(--out)}
main.full header{top:0;padding-top:6px;background:linear-gradient(#02060df2,#02060d00)}
main.full #panel{bottom:0;padding-top:32px;padding-bottom:max(7px,env(safe-area-inset-bottom));background:linear-gradient(#02060d00,#02060ded 38%,#02060d)}
main.full.idle{cursor:none}
main.full.idle #viewport{cursor:none}
main.full.idle header,main.full.idle #panel{opacity:0;pointer-events:none}
@container(max-width:842px){.identity{display:none}.wordmark{display:none}.cuts button{padding:0 9px}.modes button{min-width:78px}}
@media(max-width:1060px){.identity{display:none}.cuts button{padding:0 10px}.modes button{min-width:78px}}
@media(max-width:880px){
 .wordmark{display:none}
 .identity,#current{display:none}.chapter{font-size:11px;padding-left:7px;gap:5px}.num{display:none}
 .transport{gap:8px}.tools,.controls{gap:3px}.caption{font-size:11px}
}
@media(max-width:680px){
 main{width:95%;padding:5px 0}.cuts{padding:2px;gap:1px}.cuts svg,.hud-word{display:none}.cuts button{font-size:12px;padding:0 6px;height:27px}header{height:51px}.brand{gap:8px}.brand svg{width:29px;height:28px}
 h1{font-size:20px}.wordmark,.desktop-only,#namesButton span,.caption svg{display:none}
 .modes{height:35px}.modes button{min-width:auto;font-size:12px;padding:0 7px}
 .chapter{font-size:11px;letter-spacing:0;padding:7px 0 6px;justify-content:center}.chapter:before{top:10px;bottom:8px}
 .chapter:first-child:before{display:none}#chapters{grid-template-columns:repeat(6,minmax(0,1fr))!important}
 .controls,.tools,.speeds{gap:0}.icon{width:30px}.icon svg{width:17px;height:17px}
 #play{width:24px}#play svg{width:20px;height:20px}#expand{width:24px}
 #volume{display:none}.readout{gap:4px;font-size:11px}.transport{height:45px;gap:3px}
 .speeds button{min-width:30px;font-size:11px}.details{flex-wrap:wrap;gap:7px;padding:11px 0}
 .caption{font-size:11px}.pop{padding:10px 15px;position:relative;right:auto;top:auto;width:100%} main.full .pop{position:absolute;top:50px;right:10px;width:calc(100% - 20px)}#names{gap:6px 12px;margin:5px 0 8px}
 #names input{font-size:16px}.pop-foot{font-size:11px}
}
@media(max-width:445px){.brand{gap:4px}.brand svg{width:22px}.brand h1{white-space:nowrap;font-size:17px;letter-spacing:.06em}.modes button{padding:0 4px}.cuts button{padding:0 4px}}
@media(max-width:364px){.brand svg{display:none}.cuts{padding:1px}.cuts button{padding:0 3px}.brand h1{font-size:15px}.speeds button{min-width:25px}}
@media(max-width:385px){.brand svg{width:23px}.brand{gap:4px}h1{font-size:17px}.cuts button{font-size:11px;padding:0 4px}.readout .dim,#restart{display:none}.modes button{padding:0 5px;font-size:11px}.chapter{font-size:10px}}
@media(max-height:510px) and (orientation:landscape){main{width:min(96%,660px)}.identity,.wordmark,#current{display:none}header{height:43px}.transport{height:40px}.chapter{font-size:10px;letter-spacing:0}.num{display:none}#volume{display:none}}
@media(prefers-reduced-motion:reduce){*,*::before,*::after{animation:none!important;transition:none!important}}
</style>
</head>
<body>
<main id="app">
<header>
 <div class="brand">
  <svg viewBox="0 0 42 36" aria-hidden="true" style="stroke-width:2.2"><path d="M2 6h10l9 11L30 6h10M5 12h5l11 13 11-13h5M11 20l10 12 10-12"/><path d="M21 1l4 5-4 5-4-5Z" fill="currentColor" stroke="none"/></svg>
  <h1>雾港</h1><span class="wordmark">FOGHARBOR</span><span class="identity">E-11&nbsp; / &nbsp;九尾狐</span>
 </div>
 <div class="cuts" id="cuts" role="group" aria-label="选择预演画面">
  <button aria-pressed="true"><svg viewBox="0 0 20 20" aria-hidden="true"><path d="m10 1.7 7.3 4.1v8.4L10 18.3l-7.3-4.1V5.8Z M2.7 5.8 10 10l7.3-4.2M10 10v8.3"/></svg>插件舞台</button>
  <button aria-pressed="false"><svg viewBox="0 0 20 20" aria-hidden="true"><rect x="1.75" y="4" width="11.4" height="12" rx="1.5"/><path d="m13.3 8 5-2.8v9.6l-5-2.8Z"/></svg>电影分镜</button>
 </div>
 <div class="modes" id="modes" role="group" aria-label="HUD 显示">
  <button aria-pressed="true" aria-label="完整 HUD">完整<span class="hud-word">HUD</span></button><button aria-pressed="false" aria-label="精简 HUD">精简<span class="hud-word">HUD</span></button><button aria-pressed="false">纯镜头</button>
 </div>
</header>
<div id="viewport" role="button" tabindex="0" aria-label="暂停动画">
 <video id="scene" playsinline muted autoplay loop preload="auto" src="studio.mp4" data-feature="scene.mp4"></video>
 <canvas id="hud" width="1920" height="1080" aria-hidden="true"></canvas>
 <p id="notice" hidden role="alert">当前影片无法播放。请检查本地文件是否完整，或切换另一种预演。</p>
</div>
<div id="panel">
 <div class="rail">
  <input type="range" id="seek" min="0" max="21.5" value="0" step="0.001" aria-label="影片进度">
  <nav id="chapters" aria-label="跳至分镜"></nav>
 </div>
 <div class="transport">
  <div class="controls">
   <button id="play" class="icon" aria-label="播放" title="播放（空格）">
    <svg id="playIcon" viewBox="0 0 24 24"><path d="M5 3 21 12 5 21Z"/></svg>
    <svg id="pauseIcon" hidden viewBox="0 0 24 24"><path d="M5 4h5v16H5ZM14 4h5v16h-5Z"/></svg>
   </button>
   <button id="restart" class="icon" aria-label="从头播放" title="从头播放"><svg viewBox="0 0 24 24"><path d="M4 10a8.5 8.5 0 1 1 2 8M4 4v6h6"/></svg></button>
   <button id="mute" class="icon" aria-label="开启声音" title="开启声音（M）">
    <svg viewBox="0 0 24 24"><path d="M3 9h4l5-4v14l-5-4H3Z"/><path id="waves" hidden d="M16 8q4 4 0 8M18.8 4.9q7 7.1 0 14.2"/><path id="cross" d="m16 9 6 6m0-6-6 6"/></svg>
   </button>
   <input type="range" id="volume" min="0" max="100" step="1" value="75" aria-label="音量">
  </div>
  <div class="readout"><span id="time">00:00.0</span><span class="dim">/ 00:21.5</span></div>
  <span id="current"></span><div class="fill"></div>
  <div class="speeds" id="speeds" role="group" aria-label="播放速度">
   <button data-rate="0.5" aria-pressed="false">0.5×</button><button data-rate="1" aria-pressed="true">1×</button><button data-rate="1.5" aria-pressed="false">1.5×</button>
  </div>
  <div class="tools">
   <button id="namesButton" aria-label="编辑队员代号" title="编辑代号并查看四人同框" aria-controls="editor" aria-expanded="false">
    <svg viewBox="0 0 24 24"><circle cx="8.5" cy="7" r="3.4"/><path d="M2 20v-2a6.5 5 0 0 1 13 0v2M15 4a3.2 3.2 0 0 1 0 6m3 3q4 1 4 5v2"/></svg><span>小队代号</span>
   </button>
   <button id="expand" class="icon" aria-label="全屏" title="全屏（F）">
    <svg viewBox="0 0 24 24"><path id="expandIcon" d="M3 9V3h6m6 0h6v6m0 6v6h-6m-6 0H3v-6"/></svg>
   </button>
  </div>
 </div>
 <p id="feedback" role="status" hidden></p>
</div>
 <section id="editor" class="pop" hidden aria-label="编辑小队代号">
  <div class="names-top">小队代号<button id="done" aria-label="关闭代号编辑"><svg viewBox="0 0 24 24"><path d="m6 6 12 12M6 18 18 6"/></svg></button></div>
  <div id="names"></div>
  <div class="pop-foot">仅在本页预览，最多 7 个汉字或 12 个英文字符。<button id="resetNames">恢复默认</button></div>
 </section>
<footer class="details">
 <div class="caption">
  <svg viewBox="0 0 20 20"><circle cx="10" cy="10" r="7.5"/><path d="M10 9v5m0-9v.3"/></svg>
  <span><b>九尾狐刷新时自动播放，玩家无需指令。</b><span id="context">舞台按插件导出的物件坐标绘制，角色外观和光照为模拟。</span>两版均为离线预演。</span>
 </div>
 <button id="copy" title="在玩家控制台跳过本人的动画，队友继续观看">
  <code id="command">.fogin stop</code><svg viewBox="0 0 20 20"><rect x="7" y="7" width="10" height="10" rx="1"/><path d="M12 4V3H3v9h1"/></svg><span id="copyLabel">复制跳过指令</span>
 </button>
</footer>
<noscript>请在浏览器中启用 JavaScript，以显示 HUD 和播放控件。</noscript>
</main>
<script src="frames.js"></script>
<script>
'use strict';
const $=id=>document.getElementById(id);
const app=$('app'), video=$('scene'), seek=$('seek'), volume=$('volume');
const stage=$('viewport'), editor=$('editor'), canvas=$('hud'), ctx=canvas.getContext('2d');
const {width,height,fps,duration,frames,minimal,names}=window.FOG;
const crew=names.slice(), reels=[frames,minimal,null];
const modes=Array.from($('modes').children), rates=Array.from($('speeds').children);
const cuts=Array.from($('cuts').children);
const films=[video.getAttribute('src'),video.getAttribute('data-feature')];
let currentFilm=0;
const reduced=matchMedia('(prefers-reduced-motion: reduce)').matches;
const chapters=[[0,'迎面逼近'],[3,'开启舱门'],[7.92,'小队集结'],[12.68,'绿灯'],[14.37,'四人同框'],[18.36,'飞越雾港']];
const stageShots=[[0,'机首接近'],[.48,'停镜'],[.93,'机头推进 Ⅰ'],[1.32,'停镜'],[1.82,'机头推进 Ⅱ'],[2.34,'机首近景'],[3,'尾门闭合'],[4.66,'尾门开启'],[7.92,'编队前进'],[9.46,'左侧近景'],[10.81,'移向右侧'],[11.65,'右侧近景'],[12.68,'绿灯亮起'],[14.37,'四人同框'],[17.55,'快速拉远'],[17.89,'尾门合拢'],[18.36,'飞越雾港']];
const filmShots=[[0,'机群擦肩'],[.93,'机头推进 Ⅰ'],[1.82,'机头推进 Ⅱ'],[2.68,'压入黑场'],[3,'机舱内景'],[4.66,'尾门开启'],[7.92,'靴底特写'],[8.87,'耳机确认'],[10.78,'手势确认'],[12.68,'绿灯亮起'],[14.37,'低机位合影'],[17.55,'快速拉远'],[18.36,'飞越雾港']];
let mode=reduced?1:0, displayed=0, drawn=-1, lastChapter=-1, lastShot=-1;
let request=0, generation=0, pendingSeek=null, dragging=false, resume=false;
let idleTimer=0, flashTimer=0;
const supportsFrames=typeof video.requestVideoFrameCallback==='function' && typeof video.cancelVideoFrameCallback==='function';
const clip=t=>Math.max(0,Math.min(Number.isFinite(t)?t:0,duration));
function at(list,t){
  for(let i=list.length-1;i>0;i--) if(t+1e-6>=list[i][0]) return i;
  return 0;
}
function clock(t){
  const n=Math.floor(t*10+.0001);
  return '00:'+String(Math.floor(n/10)).padStart(2,'0')+'.'+n%10;
}
function icon(id,hidden){ $(id).toggleAttribute('hidden',hidden); }
function title(node,txt,key){
  node.setAttribute('aria-label',txt);
  node.title=key?txt+'（'+key+'）':txt;
}
function flash(text){
  clearTimeout(flashTimer);
  $('feedback').textContent=text;$('feedback').hidden=false;
  flashTimer=setTimeout(()=>{$('feedback').hidden=true;$('copyLabel').textContent='复制跳过指令';},3600);
}
const marks=chapters.map(([t,label],i)=>{
  const mark=document.createElement('button'),num=document.createElement('span');
  num.className='num';num.textContent=String(i+1).padStart(2,'0');
  mark.className='chapter';mark.append(num,label);
  title(mark,'跳至'+label+' '+clock(t));
  mark.onclick=()=>{closeEditor();jump(t);};
  $('chapters').append(mark);return mark;
});
$('chapters').style.gridTemplateColumns=chapters.map(([t],i)=>((chapters[i+1]||[duration])[0]-t)+'fr').join(' ');
canvas.width=width;canvas.height=height;seek.max=duration;
ctx.textBaseline='middle';ctx.lineJoin='round';
// All positions are exported from the C# canvas. Recompute the roster
// type size from the edited name, following Sequence.Roster in the plugin.
function paint(force=false){
  const n=Math.min(frames.length,Math.floor(displayed*fps+.00001));
  if(!force && n===drawn) return;
  drawn=n;
  ctx.clearRect(0,0,width,height);
  if(!reels[mode] || n===frames.length) return;
  for(const [x,y,w,h,color,alpha,text,align] of reels[mode][n]){
    ctx.fillStyle=color;ctx.globalAlpha=alpha;
    if(!text){
      ctx.fillRect(x-w/2,y-h/2,w,h);
      continue;
    }
    ctx.textAlign=align;
    const slot=names.indexOf(text);
    const content=slot<0?text:crew[slot];
    const face=/^[A-Za-z0-9\s._+|/:#–=\[\]-]+$/.test(content)
        ? '"SFMono-Regular",Consolas,"Liberation Mono",monospace'
        : '"PingFang SC","Microsoft YaHei","Noto Sans CJK SC",Arial,sans-serif';
    const em=slot<0?1:content.split('').reduce((acc,ch)=>acc+(ch.charCodeAt(0)<128 ? .76 : 1),0);
    const size=slot<0?h:Math.min(h,Math.floor(252/Math.max(1,em)));
    ctx.font=(size>=27?'650 ':'500 ')+size+'px '+face;
    const limit=slot>=0?252:(x===960 && y===112?249:width);
    ctx.shadowColor='#020813ed';ctx.shadowBlur=Math.max(3,h*.18);ctx.shadowOffsetY=1;
    ctx.lineWidth=Math.max(1.1,h*.059);ctx.strokeStyle='#03081399';
    ctx.strokeText(content,x,y,limit);ctx.fillText(content,x,y,limit);
    ctx.shadowColor='transparent';ctx.shadowBlur=0;ctx.shadowOffsetY=0;
  }
  ctx.globalAlpha=1;
}
function present(t){
  displayed=clip(t);
  const shots=currentFilm?filmShots:stageShots;
  const i=at(chapters,displayed), k=at(shots,displayed);
  if(i!==lastChapter){
    marks.forEach((el,j)=>el.setAttribute('aria-current',i===j?'step':'false'));
    lastChapter=i;
  }
  if(k!==lastShot){ $('current').textContent=shots[k][1];lastShot=k; }
  if(!dragging) seek.value=displayed;
  seek.style.setProperty('--pos',displayed*100/duration+'%');
  $('time').textContent=clock(displayed);
  seek.setAttribute('aria-valuetext',clock(displayed)+' '+shots[k][1]);
  paint();
}
function selectMode(i){
  mode=i;
  $('modes').style.setProperty('--mode',i);
  modes.forEach((el,j)=>el.setAttribute('aria-pressed',String(j===i)));
  if(i===2) closeEditor();
  // Redraw the already presented sample without pausing, seeking or touching the soundtrack.
  paint(true);
}
modes.forEach((el,i)=>el.onclick=()=>selectMode(i));
rates.forEach(btn=>btn.onclick=()=>{
  video.playbackRate=Number(btn.dataset.rate);
  rates.forEach(other=>other.setAttribute('aria-pressed',String(other===btn)));
});
function invalidate(){
  generation++;
  if(!request)return;
  if(supportsFrames)video.cancelVideoFrameCallback(request);
  else cancelAnimationFrame(request);
  request=0;
}
function schedule(){
  if(request || video.paused || video.ended || video.seeking || document.hidden || dragging || pendingSeek!==null)return;
  const origin=generation;
  function next(now,meta){
    if(origin!==generation)return;
    request=0;
    if(!video.seeking && !dragging && !video.paused)present(meta?meta.mediaTime:video.currentTime);
    schedule();
  }
  request=supportsFrames?video.requestVideoFrameCallback(next):requestAnimationFrame(next);
}
function state(){
  const paused=video.paused || video.ended;
  icon('playIcon',!paused);icon('pauseIcon',paused);
  const txt=paused?'播放':'暂停';
  title($('play'),txt,'空格');stage.setAttribute('aria-label',txt+'动画');
  wake();
}
function jump(t){
  invalidate();present(t);
  if(video.readyState<1){pendingSeek=displayed;return;}
  pendingSeek=null;
  video.currentTime=displayed;
  if(!video.seeking)schedule();
}
// Reuse the one video element for both films. Set the position before calling
// play() so the replacement soundtrack cannot be heard starting at zero.
function switchFilm(i){
  if(i===currentFilm && !video.error)return;
  const stateBefore={t:pendingSeek??displayed,playing:!video.paused && !video.ended,
      rate:video.playbackRate,volume:video.volume,muted:video.muted};
  currentFilm=i;lastShot=-1;invalidate();
  cuts.forEach((el,j)=>el.setAttribute('aria-pressed',String(j===i)));
  $('context').textContent=i?'电影分镜展示完整镜头设计。':'舞台按插件导出的物件坐标绘制，角色外观和光照为模拟。';
  $('notice').hidden=true;
  pendingSeek=stateBefore.t;
  video.autoplay=false;video.pause();
  video.src=films[i];video.load();
  video.defaultPlaybackRate=stateBefore.rate;
  video.playbackRate=stateBefore.rate;
  video.muted=stateBefore.muted;
  try{video.volume=stateBefore.volume;}catch{}
  try{video.currentTime=stateBefore.t;}catch{}
  if(video.readyState>=1)jump(stateBefore.t);
  if(stateBefore.playing)play();
  state();audioState();
}
cuts.forEach((el,i)=>el.onclick=()=>switchFilm(i));
function play(){
  closeEditor();
  if(video.ended || displayed>=duration-.0001)jump(0);
  const result=video.play();
  if(result)result.catch(err=>{
    if(err.name==='AbortError')return;
    state();
    if(!video.error)flash('点击画面开始播放');
  });
}
function toggle(){
  if(video.paused || video.ended)play();else video.pause();
}
video.addEventListener('loadedmetadata',()=>{if(pendingSeek!==null)jump(pendingSeek);});
video.addEventListener('loadeddata',()=>{if(!dragging && !video.seeking && pendingSeek===null)present(video.currentTime);schedule();});
video.addEventListener('play',()=>{state();schedule();});
video.addEventListener('playing',()=>{state();schedule();});
video.addEventListener('pause',()=>{
  invalidate();
  if(!dragging && !video.seeking && pendingSeek===null)present(video.currentTime);
  state();
});
video.addEventListener('seeking',invalidate);
video.addEventListener('seeked',()=>{if(!dragging && pendingSeek===null){present(video.currentTime);schedule();}});
video.addEventListener('ended',()=>{invalidate();present(duration);state();});
video.addEventListener('error',()=>{invalidate();$('notice').hidden=false;});
document.addEventListener('visibilitychange',()=>{
  invalidate();
  if(!document.hidden && pendingSeek===null){present(video.currentTime);schedule();}
});
$('play').onclick=toggle;
$('restart').onclick=()=>{jump(0);play();};
stage.onclick=()=>{if(editor.hidden)toggle();else closeEditor();};
seek.addEventListener('pointerdown',()=>{
  resume=!video.paused;dragging=true;
  invalidate();video.pause();
});
seek.addEventListener('input',()=>jump(Number(seek.value)));
function endSeek(){
  if(!dragging)return;
  dragging=false;
  jump(Number(seek.value));
  if(resume){resume=false;play();}
}
window.addEventListener('pointerup',endSeek);
window.addEventListener('pointercancel',endSeek);
window.addEventListener('blur',endSeek);
function audioState(){
  const off=video.muted || video.volume===0;
  icon('waves',off);icon('cross',!off);
  title($('mute'),off?'开启声音':'静音','M');
  volume.value=Math.round(video.volume*100);
  volume.style.setProperty('--pos',(off?0:volume.value)+'%');
}
function setSound(level){
  try{video.volume=level;}catch{}
  video.muted=level===0;audioState();
}
$('mute').onclick=()=>{
  if(video.volume===0)setSound(.75);
  else{video.muted=!video.muted;audioState();}
};
volume.oninput=()=>setSound(Number(volume.value)/100);
video.addEventListener('volumechange',audioState);
// Keep the exported HUD in the same 16:9 box as the film, even on ultrawide monitors.
function wake(){
  clearTimeout(idleTimer);app.classList.remove('idle');
  if(!app.classList.contains('full') || video.paused || !editor.hidden)return;
  idleTimer=setTimeout(()=>{
    if(!video.paused && !dragging && editor.hidden && !app.querySelector(':focus-visible'))app.classList.add('idle');
  },2100);
}
function setFull(flag){
  app.classList.toggle('full',flag);
  document.body.classList.toggle('expanded',flag);
  $('expandIcon').setAttribute('d',flag?'M9 3v6H3m18 0h-6V3m0 18v-6h6M3 15h6v6':'M3 9V3h6m6 0h6v6m0 6v6h-6m-6 0H3v-6');
  title($('expand'),flag?'退出全屏':'全屏','F');wake();
}
async function fullscreen(){
  if(document.fullscreenElement){
    try{await document.exitFullscreen();}catch{}
    setFull(!!document.fullscreenElement);return;
  }
  if(app.classList.contains('full')){setFull(false);return;}
  if(app.requestFullscreen){
    try{await app.requestFullscreen();setFull(true);return;}catch{}
  }
  setFull(true);
}
$('expand').onclick=fullscreen;
document.addEventListener('fullscreenchange',()=>setFull(document.fullscreenElement===app));
for(const name of ['pointermove','pointerdown','focusin','keydown'])app.addEventListener(name,wake);
function cleaned(raw,i){
  let s='',units=0;
  for(const ch of raw.split('')){
    if(!/[\p{L}\p{Nd} _·.丨-]/u.test(ch))continue;
    if(ch===' ' && (!s || s.endsWith(' ')))continue;
    units+=ch.charCodeAt(0)<128?7:12;
    if(units>84)break;
    s+=ch;
  }
  return s.trim() || names[i];
}
const editors=names.map((name,i)=>{
  const field=document.createElement('input'),label=document.createElement('label'),num=document.createElement('span');
  num.textContent='0'+(i+1);
  field.value=name;field.type='text';field.placeholder=name;field.autocomplete='off';field.maxLength=32;field.spellcheck=false;
  field.setAttribute('aria-label','第'+(i+1)+'位队员代号');
  field.oninput=()=>{crew[i]=cleaned(field.value,i);paint(true);};
  field.onblur=()=>{field.value=crew[i];};
  field.onfocus=()=>field.select();
  field.onkeydown=e=>{if(e.key==='Enter' && !e.isComposing){closeEditor();$('namesButton').focus();}};
  label.append(num,field);$('names').append(label);
  return field;
});
function closeEditor(){
  editor.hidden=true;$('namesButton').setAttribute('aria-expanded','false');wake();
}
$('namesButton').onclick=()=>{
  if(!editor.hidden){closeEditor();return;}
  video.pause();selectMode(0);jump(16.25);
  editor.hidden=false;$('namesButton').setAttribute('aria-expanded','true');wake();editors[0].focus();
};
$('done').onclick=()=>{closeEditor();$('namesButton').focus();};
$('resetNames').onclick=()=>{editors.forEach((input,i)=>crew[i]=input.value=names[i]);paint(true);};
$('copy').onclick=async()=>{
  const text=$('command').textContent;
  let copied=false;
  try{await navigator.clipboard.writeText(text);copied=true;}catch{
    const range=document.createRange();
    range.selectNodeContents($('command'));
    const sel=window.getSelection();sel.removeAllRanges();sel.addRange(range);
    try{copied=!!document.execCommand('copy');}catch{}
    if(copied)sel.removeAllRanges();
  }
  $('copyLabel').textContent=copied?'已复制':'已选中';
  flash(copied?'只在想跳过时打开玩家控制台粘贴。队友会继续观看。':'已选中指令，请按 ⌘C 或 Ctrl+C 复制。');
};
document.addEventListener('keydown',e=>{
  if(e.altKey || e.ctrlKey || e.metaKey || e.isComposing)return;
  if(e.key==='Escape'){
    if(!editor.hidden){closeEditor();$('namesButton').focus();}
    else if(app.classList.contains('full') && !document.fullscreenElement)setFull(false);
    return;
  }
  if(e.target.tagName==='INPUT')return;
  if((e.code==='Space' && e.target.tagName!=='BUTTON') || (e.key==='Enter' && e.target===stage)){
    e.preventDefault();if(!e.repeat)toggle();return;
  }
  if(e.key==='ArrowRight' || e.key==='ArrowLeft'){
    e.preventDefault();const d=e.key==='ArrowRight'?1:-1;
    jump(video.paused?(Math.floor(displayed*fps+.00001)+d)/fps:displayed+d);
  }else if(e.code==='KeyM' && !e.repeat)$('mute').click();
  else if(e.code==='KeyF' && !e.repeat)fullscreen();
});
if(video.error)$('notice').hidden=false;
video.muted=true;
try{video.volume=.75;}catch{}
audioState();selectMode(mode);state();present(video.currentTime);
if(reduced){video.autoplay=false;video.pause();jump(16.25);}
else{play();schedule();}
</script>
</body>
</html>
'''

if __name__=='__main__':
    build()
