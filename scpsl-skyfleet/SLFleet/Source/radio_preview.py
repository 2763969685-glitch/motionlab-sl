"""Package a single-file scene and audio reference with the actual match clips."""
import base64,json,subprocess
from pathlib import Path
here=Path(__file__).resolve().parent
root=here.parent
def b64(content): return base64.b64encode(content).decode('ascii')
def clip(key):
    buf=(root/'Local'/'Voices'/(key+'.pcm')).read_bytes()
    return 'data:audio/mpeg;base64,'+b64(subprocess.check_output(['ffmpeg','-hide_banner','-loglevel','error','-f','s16le','-ar','48000','-ac','1','-i','pipe:','-c:a','libmp3lame','-b:a','96k','-f','mp3','pipe:'],input=buf))
cues=[
    ('lobby','大厅选机','Transit Bay Seven. Choose your flight crew.'),
    ('ready','编队就绪','Formation ready.'),
    ('start','比赛开始','Pilots, go!'),
    ('storm','雨夜侦察','Low visibility. Scouts, share bearings.'),
    ('last','最后十秒','Ten seconds remaining.'),
    ('goc','自由之鸟胜','Free Birds win.'),
    ('foundation','女武神胜','Valkyries win.'),
    ('draw','平局','Match drawn.'),
    ('return','返回大厅','Return to Bay Seven.'),
    ('tick','倒计时','Countdown'),
    ('scan','侦察提示','Scan'),
    ('score','得分提示','Score')]
assets=[[k,label,caption,clip(k)] for k,label,caption in cues]
doc=(root/'Weather.html').read_text(encoding='utf8')
doc=doc.replace('<title>SL 天空试飞','<title>07 · 空域与英文电台').replace('<nav>','<nav><button id="bay">07 大厅</button>')
css="""
#view{aspect-ratio:1.99}
#hangar{position:absolute;inset:0;background:linear-gradient(#0000 32%,#020b17df 95%), url(data:image/webp;base64,ROOM) center/cover;z-index:2;cursor:default;color:#f0f8ff;display:flex;flex-direction:column;align-items:center;justify-content:flex-end;gap:7px;text-align:center;padding:16px 8px 18px;text-shadow:0 2px 4px #020a15}
#hangar[hidden]{display:none}
#hangar b{font-size:clamp(17px,3vw,23px);font-weight:650}
#hangar small{font-size:12px;letter-spacing:.12em;font-weight:600;color:#99e5ff}
#hangar em{font-size:12px;font-style:normal;color:#b6cfdc}
#match{display:flex;align-items:center;font-size:13px;gap:12px;margin-top:12px}#ready{flex:1;min-width:50px;accent-color:var(--primary,#389adc)}#players{font-variant-numeric:tabular-nums}#allocation{font-weight:600;font-variant-numeric:tabular-nums}#console{display:flex;align-items:center;gap:11px;border-top:1px solid var(--border,#a6b4c2);margin-top:12px;padding-top:13px}
#listen{border-radius:50%;width:40px;height:40px;display:grid;place-items:center;flex-shrink:0;color:var(--primary-foreground,#fff);background:var(--primary,#184669);padding:0;border:0}
#listen svg{width:18px;height:18px;fill:currentColor}
#track{min-width:0;flex:1;font-size:14px;font-weight:540;line-height:1.4}
#track small{display:block;color:var(--muted-foreground,#697d8e);font:11px var(--font-mono,monospace);letter-spacing:.08em;margin-bottom:4px}
#bars{display:flex;height:23px;gap:3px;align-items:center}
#bars i{display:block;width:3px;border-radius:3px;background:var(--muted-foreground,#69839b);opacity:.35}
#bars i.lit{opacity:1;background:var(--primary,#13496d)}
@media(max-width:530px){#view{aspect-ratio:1.2}#hangar{font-size:12px;gap:5px;padding-bottom:13px}#hangar em{font-size:11px}#console{flex-wrap:wrap;gap:9px}#track{flex-basis:calc(100% - 55px);font-size:13px}#bars{margin-left:50px}header{gap:6px}button,select{font-size:12px;padding:5px 6px}#play{display:none}#kind{max-width:112px}footer{gap:2px}}
""".replace('ROOM',b64((here/'Transit07.webp').read_bytes()))
doc=doc.replace('</style> ', '</style>').replace('</style>',css+'</style>')
doc=doc.replace('<div id="view"></div>','''<div id="view"><div id="hangar"><small>TRANSIT　07　 /　 选择飞行员</small><b id="plane"></b><span id="job"></span><em>J / K　选机　　 V　换队　　 L　天气　　 R　准备</em></div></div>''')
doc=doc.replace('</footer>','''</footer><div id="match"><label for="ready">准备人数　<span id="players"></span></label><input type="range" id="ready" min="1" max="32" value="17"><output id="allocation" for="ready"></output></div><div id="console"><button id="listen" aria-label="播放英文广播"></button><div id="track"><small>FLIGHT RADIO　/　EN</small><span id="words" aria-live="polite"></span></div><div id="bars" aria-hidden="true"></div><select id="cue" aria-label="选择广播片段"></select></div>''')
js="""<script>
(()=>{
 const el=id=>document.getElementById(id), cues=AUDIO, voice=new Audio(), kind=el('kind'), choice=el('cue'), toggle=el('listen'), bay=el('bay'), hangar=el('hangar'), wave=el('bars');
 const slider=el('ready');
 function refresh(){
    const n=Number(slider.value), team=Math.ceil(n/2);
    el('players').textContent=n+' 人';
    el('allocation').textContent=team+'v'+team+(n%2?'　补 1 个 AI':'　全真人');
 }
 slider.oninput=refresh; refresh();
 let raf;
 const shape=[3,7,14,9,18,12,21,10,7,13,16,6,11,20,14,8,5,12,7,3];
 shape.forEach(h=>{const i=document.createElement('i'); i.style.height=h+'px';wave.append(i)});
 const button=playing=>{
    toggle.innerHTML='<svg viewBox="0 0 24 24"><path d="'+(playing?'M6 4h4v16H6zm8 0h4v16h-4z':'M6 3v18l15-9z')+'"/></svg>';
    toggle.setAttribute('aria-label',playing?'暂停':'播放英文广播')
 };
 function progress(){
    const n=voice.duration?voice.currentTime/voice.duration:0;
    [...wave.children].forEach((item,i)=>item.classList.toggle('lit',i<shape.length*n));
    if(!voice.paused)raf=requestAnimationFrame(progress)
 }
 function set(i,play=false){
    voice.pause();choice.selectedIndex=i;voice.src=cues[i][3];el('words').textContent=cues[i][2];button(false);progress();
    if(play)start()
 }
 function start(){voice.play().catch(()=>{button(false);el('words').textContent='浏览器未播放音频，请使用随包 WAV 试听。'})}
 voice.onplaying=()=>{button(true);cancelAnimationFrame(raf);progress()};
 voice.onpause=()=>{button(false);progress()};
 voice.onended=()=>{button(false);progress()};
 toggle.onclick=()=>voice.paused?start():voice.pause();
 cues.forEach(([k,name],i)=>choice.add(new Option(('0'+(i+1)).slice(-2)+'　'+name,i)));
 choice.onchange=()=>set(choice.selectedIndex,true);
 function lobby(){
   const i=kind.selectedIndex;
   el('plane').textContent=(i<4?'女武神':'自由之鸟')+'　'+kind.options[i].textContent;
   el('job').textContent=['聚焦　·　短时间加速光环充能','侦察　·　雨夜共享方位，晴天恢复机动','护航　·　为同队展开临时护盾','补给　·　恢复受损队友一格护盾'][i%4];
   el('readout').textContent='07 号转运站　·　选机示意';
   el('readout').nextElementSibling.textContent='演出位已预留';
   el('play').hidden=true;
   for(const id of ['day','night'])el(id).setAttribute('aria-pressed','false');
   bay.setAttribute('aria-pressed','true');hangar.hidden=false
 }
 kind.addEventListener('change',()=>{if(!hangar.hidden)lobby()});
 for(const id of ['day','night'])el(id).addEventListener('click',()=>{
   hangar.hidden=true;bay.setAttribute('aria-pressed','false');el('readout').nextElementSibling.textContent='拖动看机身　·　SL 模型离线预览';set(id=='day'?2:3)
 });
 bay.onclick=()=>{el('day').click();lobby();set(0)};
 hangar.addEventListener('pointerdown',e=>e.stopPropagation());
 if(location.hash=='#day'||location.hash=='#night')el(location.hash.slice(1)).click();
 else{lobby();set(0)}
})();
</script>""".replace('AUDIO',json.dumps(assets,ensure_ascii=False))
(root/'Transit07.html').write_text(doc.replace('</body>',js+'</body>'),encoding='utf8')
