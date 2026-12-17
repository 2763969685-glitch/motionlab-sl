(() => {
'use strict';
const $ = s => document.querySelector(s);
const $$ = s => [...document.querySelectorAll(s)];
const files = window.DOSSIERS;
const icons = {
 folder:'<path d="M2 19V5a1 1 0 0 1 1-1h6l2 2h10a1 1 0 0 1 1 1v12a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1ZM2 9.5h20"/>',
 grid:'<path d="M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z"/>',
 bookmark:'<path d="M5 4a1 1 0 0 1 1-1h12a1 1 0 0 1 1 1v17l-7-4.4L5 21z"/>',
 search:'<circle cx="10.5" cy="10.5" r="7.4"/><path d="m16 16 5 5"/>',
 loud:'<path d="M3 9v6h4l5 4V5L7 9H3Zm13-1a6 6 0 0 1 0 8m3-11a10.4 10.4 0 0 1 0 14"/>',
 mute:'<path d="M3 9v6h4l5 4V5L7 9H3Zm13 0 6 6m0-6-6 6"/>',
 expand:'<path d="M3 9V3h6m6 0h6v6m0 6v6h-6M9 21H3v-6"/>',
 shrink:'<path d="M9 3v6H3m12-6v6h6m0 6h-6v6m-6 0v-6H3"/>',
 overview:'<path d="M5 3h10l4 4v14H5zM14 3v5h5M9 12h6m-6 4h5"/>',
 file:'<path d="M6 3h13v18H6a2 2 0 0 1-2-2V5q0-2 2-2Zm-2 16q0-2 2-2h13M8 7h7m-7 4h5"/>',
 box:'<path d="m12 2 9 5v10l-9 5-9-5V7zM3 7l9 5 9-5m-9 5v10m-4.5-17.5 9 5"/>',
 finger:'<path d="M5.5 4.8a10.2 10.2 0 0 1 13.3.2M2.6 13a9.4 9.4 0 0 1 18.8-.9M4.8 17c1.1-2.5.1-5 1.9-7.6a6.4 6.4 0 0 1 11.6 3.5c0 1.8-.1 4.5.5 5.5M7.3 19.2C9.8 15.6 7.1 10 12 10c2.2 0 3.1 1.6 3 3.7-.1 2.5-.4 4.3.5 6.8M12 13.4c.1 3.3-.5 6.6-1.6 8"/>',
 play:'<circle cx="12" cy="12" r="10"/><path fill="currentColor" stroke="none" d="M9.5 6.9 17 12l-7.5 5.1z"/>',
 pause:'<circle cx="12" cy="12" r="10"/><path stroke-width="2.5" d="M10 8v8m4-8v8"/>',
 zoom:'<circle cx="10.6" cy="10.6" r="7.5"/><path d="M7.3 10.6h6.6m-3.3-3.3v6.6m5.5 2.2 5 5"/>',
 user:'<circle cx="12" cy="7" r="4"/><path d="M4.5 21v-1.8a7.5 6.5 0 0 1 15 0V21z"/>',
 pin:'<path d="M19.5 10C19.5 15.2 12 22 12 22S4.5 15.2 4.5 10a7.5 7.5 0 0 1 15 0Z"/><circle cx="12" cy="10" r="2.7"/>',
 shield:'<path d="m3.8 5.3 8.2-3.1 8.2 3.1V12q0 5.5-8.2 10-8.2-4.5-8.2-10zM8.4 11.8l2.5 2.6 4.8-5.1"/>',
 lock:'<rect x="4" y="10.5" width="16" height="11" rx="1"/><path d="M7 10V7a5 5 0 0 1 10 0v3m-5 5v2"/>',
 left:'<path d="m15.5 5-7 7 7 7"/>',right:'<path d="m8.5 5 7 7-7 7"/>',
 arrow:'<path d="M2.5 12h19m-6-6 6 6-6 6"/>',
 close:'<path d="M5 5l14 14M19 5 5 19"/>',
 minus:'<path d="M5 12h14"/>',plus:'<path d="M5 12h14m-7-7v14"/>',
 reset:'<path d="M3 5v6h6M3.4 10.5A9 9 0 1 1 5 18"/>',
 info:'<circle cx="12" cy="12" r="9"/><path d="M12 11v5m0-9v.6"/>'
};
const icon = k => '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round" stroke-linecap="round" aria-hidden="true">'+icons[k]+'</svg>';
$$('[data-icon]').forEach(n => n.outerHTML=icon(n.dataset.icon));
const voice = $('#voice'), modal = $('#modal'), art = $('#portrait');
const two = n => String(n).padStart(2,'0');
const time = n => two(Math.floor(n/60))+':'+two(Math.floor(n%60));
const preferences = {
 get(key, fallback){try{return JSON.parse(localStorage.getItem('scp-v1-'+key))??fallback}catch{return fallback}},
 set(key,value){try{localStorage.setItem('scp-v1-'+key,JSON.stringify(value))}catch{}}
};
const saved = new Set(preferences.get('saved',[]));
let sound = preferences.get('sound',true), current=0, section=0, page='', ctx;
const src = (f,ext='webp') => window.MEDIA?.[f.id+'.'+ext] || 'assets/'+f.id+'.'+ext;
const mark = (el,active) => el.setAttribute('aria-pressed',String(active));
function replay(el,cls='enter'){
 el.classList.remove(cls);
 void el.offsetWidth;
 el.classList.add(cls);
}
function drawDial(){
 let rings='<circle r="265" stroke-width="1" opacity=".58"/><circle r="253" opacity=".42"/><circle r="221" opacity=".25"/><circle r="210" opacity=".36" stroke-dasharray="1 5"/>';
 for(let i=0;i<240;i++){
   let l=i%10===0?14:i%5===0?9:4;
   rings+='<path transform="rotate('+i*1.5+')" d="M0-249v'+l+'" opacity="'+(i%5===0?.68:.42)+'"/>';
 }
 for(let i=0;i<4;i++){
  rings+='<g transform="rotate('+i*90+')"><path d="M-64-266.4A274 274 0 0 1 64-266.4" stroke-width="1.8"/><path d="M0-292v64" stroke-width="1.1"/><path d="M0-271 5-265 0-259-5-265Z" fill="currentColor"/><path d="M-7-231H7" stroke-width="1.25"/><path d="M0-215v66" opacity=".35" stroke-dasharray="2 4"/><g transform="rotate(45)"><path d="M0-275v20M-5-265H5" stroke-width="1.2"/><circle cy="-265" r="3" fill="var(--paper)"/></g><path d="M-126-225A258 258 0 0 1-94-240" stroke-width="2"/></g>';
 }
 $('#dial').innerHTML=rings;
}
function drawBarcode(id){
 let bars='',seed=+id;
 for(let x=0;x<190;){
  seed=(seed*9301+49297)%233280;
  const w=[1,2,1,2,4,1,3,1,2][seed%9];
  bars+='<rect x="'+x+'" width="'+w+'" height="34" fill="currentColor"/>';
  x+=w+(seed%4===0?3:seed%3===0?2:1);
 }
 $('#barcode').innerHTML=bars;
 $('#serial').textContent='SCP-'+id+'-CN-04';
}
function drawWave(id){
 let html='';
 for(let x=1;x<160;x+=3.25){
  let h=2+(9+Math.sin(x*.12)*6+Math.cos(x*.21)*6+Math.sin(x*.39)*4)*(.42+Math.abs(Math.sin(x*49+Number(id)))*.95);
  h=Math.max(2.4,h);
  html+='<rect x="'+x+'" y="'+(16-h/2)+'" width="1.8" height="'+h+'" fill="currentColor"/>';
 }
 $('#waves').innerHTML=html;
}
function updateTime(){
 const pct=voice.duration?voice.currentTime/voice.duration:0;
 $('#seek').value=pct*1000;
 $('#elapsed').textContent=time(voice.currentTime);
 if(voice.duration) $('#duration').textContent=time(voice.duration);
 $('#seek').setAttribute('aria-valuetext',$('#elapsed').textContent+' / '+$('#duration').textContent);
 $$('#waves rect').forEach((r,i)=>r.style.color=i/49<pct?'var(--red)':'');
}
function syncPlay(){
 $('#play svg').outerHTML=icon(voice.paused?'play':'pause');
 $('#play').title=(voice.paused?'播放':'暂停')+'语音简报 (空格)';
 $('#play span').textContent=voice.paused?(voice.currentTime&&!voice.ended?'继续播放':'语音简报'):'暂停播放';
}
function syncSound(){
 const el=$('[data-action=sound]');
 el.innerHTML=icon(sound?'loud':'mute');
 el.title=(sound?'关闭':'打开')+'音效';
 el.setAttribute('aria-label',el.title);
 voice.muted=!sound;
}
function clickSound(){
 if(!sound || !window.AudioContext || !voice.paused) return;
 try{
  ctx ||= new AudioContext();
  const oscillator=ctx.createOscillator(), gain=ctx.createGain(), t=ctx.currentTime;
  oscillator.type='triangle';
  oscillator.frequency.setValueAtTime(740,t);
  oscillator.frequency.exponentialRampToValueAtTime(180,t+.048);
  gain.gain.setValueAtTime(.042,t);
  gain.gain.exponentialRampToValueAtTime(.001,t+.052);
  oscillator.connect(gain).connect(ctx.destination);
  oscillator.start();oscillator.stop(t+.055);
 }catch{}
}
async function play(){
 if(!voice.paused){voice.pause();return}
 if(!sound){sound=true;syncSound();preferences.set('sound',sound)}
 try{await voice.play()}catch(e){if(e.name!=='AbortError')notify('此浏览器无法播放简报')}
}
for(const event of ['loadedmetadata','timeupdate','ended']) voice.addEventListener(event,updateTime);
for(const event of ['play','pause','ended']) voice.addEventListener(event,syncPlay);
$('#seek').addEventListener('input',e=>{if(voice.duration){voice.currentTime=e.target.value/1000*voice.duration;updateTime()}});
function syncSaved(){
 const on=saved.has(files[current].id);
 const button=$('.save');
 mark(button,on);
 button.title=on?'取消收藏':'收藏项目';
 button.setAttribute('aria-label',button.title);
 $$('.thumb').forEach((el,i)=>el.dataset.saved=saved.has(files[i].id));
}
function save(i=current){
 const f=files[i], adding=!saved.has(f.id);
 if(adding)saved.add(f.id);else saved.delete(f.id);
 preferences.set('saved',[...saved]);
 syncSaved();
 if(modal.open && (page==='favorites'||page==='library')) results();
 else if(!modal.open)notify('SCP-'+f.id+(adding?' 已加入收藏':' 已取消收藏'));
}
let messageTimer;
function notify(text){
 const el=$('#toast');
 el.textContent=text;
 el.classList.add('show');
 clearTimeout(messageTimer);
 messageTimer=setTimeout(()=>el.classList.remove('show'),1900);
}
function showSection(n,animate=true){
 section=n;
 $$('[data-section]').forEach((el,i)=>mark(el,n===i));
 const f=files[current], body=$('#content');
 let data='';
 if(n===0){
  const rows=[[f.id==='049'?'user':'box','项目类型',f.kind],['pin','收容站点',f.site],['shield','收容状态','已收容']];
  data='<p class="description">'+f.summary+'</p><dl class="facts">'+rows.map(([symbol,k,v])=>'<div><dt>'+icon(symbol)+k+'</dt><dd class="'+(v.startsWith('Site')?'site':'')+'">'+v+'</dd></div>').join('')+'</dl>';
 }else{
  const blocks=[null,f.containment,f.properties,f.logs][n];
  data='<div class="section-page">'+blocks.map((p,i)=>'<div><h3>'+(p.title||[['',''],['收容规程','特别指令'],['特性描述','观察结果']][n][i])+'</h3><p>'+(p.text||p)+'</p></div>').join('')+'</div>';
 }
 body.innerHTML=data;
 body.scrollTop=0;
 if(animate)replay(body);
}
function select(i,animate=true,reset=false){
 current=(i+files.length)%files.length;
 const f=files[current];
 document.title='SCP-'+f.id+' '+f.name+' · SCP 基金会';
 if(!$('#terminal').hidden)document.dispatchEvent(new CustomEvent('filevisit',{detail:f.id}));
 $('#identity').innerHTML='<h1>SCP-'+f.id+'</h1><div class="stamp" aria-label="收容等级 '+f.type+'">'+f.type+'</div><div class="names"><strong>'+f.name+'</strong><span class="'+(f.en.length>17?'long':'')+'">'+f.en+'</span></div>';
 $('#position').textContent=two(current+1);
 $('#fig').textContent='FIG. '+two(current+1);
 art.src=src(f);art.alt=f.name+' · 档案插图';
 $('#art').setAttribute('aria-label','放大查看'+f.name+'插图');
 if(animate){replay(art);replay($('#dial'),'spin');replay($('#identity'))}
 $$('.thumb').forEach((el,j)=>el.setAttribute('aria-current',String(j===current)));
 voice.pause();voice.src=src(f,'mp3');voice.load();
 $('#duration').textContent='--:--';
 drawWave(f.id);syncPlay();updateTime();
 drawBarcode(f.id);syncSaved();showSection(reset?0:section,animate);
}
function init(){
 drawDial();
 $('#thumbs').innerHTML=files.map((f,i)=>'<button class="thumb" data-select="'+i+'" title="'+f.name+'" aria-label="SCP-'+f.id+' '+f.name+'"><img src="'+src(f)+'" alt="" draggable="false"><span>SCP-'+f.id+'</span></button>').join('');
 syncSound();select(0,false);
}



function openPanel(name,title,body){
 page=name;
 modal.className=name;
 modal.innerHTML='<div class="panel"><div class="panel-top"><h2 id="modalTitle">'+title+'</h2><button class="dismiss" data-action="close" aria-label="关闭"><small>ESC</small>'+icon('close')+'</button></div>'+body+'</div>';
 modal.showModal();
 modal.scrollTop=0;
}
function library(name='library',focus=false){
 openPanel(name,icon(name==='favorites'?'bookmark':'grid')+(name==='favorites'?'我的收藏':'项目索引'),
  '<div class="tools"><label>'+icon('search')+'<input id="query" type="search" placeholder="搜索编号、名称、特性…" autocomplete="off" aria-label="检索档案"></label>'+
  '<div id="filters">'+['全部','Safe','Euclid','Keter'].map((t,i)=>'<button data-filter="'+t+'" aria-pressed="'+(!i)+'">'+t+'</button>').join('')+'</div></div>'+
  '<div class="results" id="results"></div><div class="library-bottom"><span class="total"></span><button data-action="about">'+icon('info')+'资料来源</button></div>');
 $('#query').addEventListener('input',results);
 $('#query').addEventListener('keydown',e=>{if(e.key==='Enter'&&!e.isComposing){e.preventDefault();$('#results [data-select]')?.click()}});
 if(focus) $('#query').focus();
 results();
}
function results(){
 const term=$('#query').value.toLowerCase().replace(/[\s-]+/g,'');
 const filter=$('#filters [aria-pressed=true]').dataset.filter;
 const list=files.filter(f=>(page!=='favorites'||saved.has(f.id))&&(filter==='全部'||filter===f.type)&&
  ('SCP'+f.id+f.name+f.en+f.type+f.site+f.kind+f.summary+f.properties.join('')+f.containment.join('')+f.logs.map(l=>l.title+l.text).join('')).toLowerCase().replace(/[\s-]+/g,'').includes(term));
 const emptyFavorites=page==='favorites'&&!saved.size;
 const rows=list.map(f=>{
  const i=files.indexOf(f), active=saved.has(f.id);
  return '<div class="result"><button data-select="'+i+'"><img src="'+src(f)+'" alt=""><span><b>SCP-'+f.id+'</b><strong>'+f.name+'</strong><small>'+f.type.toUpperCase()+'</small></span></button><button class="flag '+(active?'marked':'')+'" data-flag="'+i+'" title="'+(active?'取消收藏':'收藏项目')+'" aria-label="'+(active?'取消收藏':'收藏')+f.name+'">'+icon('bookmark')+'</button></div>';
 }).join('');
 $('#results').innerHTML=rows||'<div class="empty">'+icon(emptyFavorites?'bookmark':'search')+(emptyFavorites?'还没有收藏项目':'未找到符合条件的档案')+'<button class="cut current" data-action="'+(emptyFavorites?'library':'clear')+'">'+(emptyFavorites?'浏览项目索引':'清除筛选')+icon('arrow')+'</button></div>';
 $('.total').textContent='共 '+list.length+' 份档案';
}
const link=(url,title)=>'<a target="_blank" rel="noopener noreferrer" href="'+url+'">'+title+'</a>';
const license=link('https://creativecommons.org/licenses/by-sa/3.0/','CC BY-SA 3.0');
function read(){
 const f=files[current];
 const paragraphs=arr=>arr.map(p=>'<p>'+p+'</p>').join('');
 openPanel('read',icon('file')+'收容档案',
  '<div class="paper" tabindex="0"><div class="document-head"><h3>SCP-'+f.id+'<span>'+f.name+'</span></h3><b>'+f.type.toUpperCase()+'</b></div>'+
  '<div class="spec">项目类型　'+f.kind+'<span>收容站点　'+f.site+'</span></div>'+
  '<h3>项目概览</h3><p>'+f.summary+'</p><h3>特殊收容措施</h3>'+paragraphs(f.containment)+'<h3>异常特性</h3>'+paragraphs(f.properties)+
  '<h3>附录记录</h3>'+f.logs.map((l,i)=>'<h4>'+f.id+'-'+two(i+1)+'　'+l.title+'</h4><p>'+l.text+'</p>').join('')+
  '<div class="credits">根据 '+link(f.url,'SCP-'+f.id)+' 改编　/　'+f.author+'<br>中文节选与插图采用 '+license+' 许可。'+(f.id==='860'?'　'+link('https://scp-wiki.wikidot.com/document-860-i-and-ii','探索记录原文'):'')+'</div></div>');
 $('.paper').focus({preventScroll:true});
}
function about(){
 openPanel('about',icon('info')+'终端信息',
  '<div class="paper"><h3>基金会收容档案</h3><p>本终端是 SCP 基金会的同人作品。项目与权限设定均属虚构。档案按原文节选改写，插图为艺术演绎，语音由本机合成。收藏保存在当前浏览器中。</p>'+
  '<h3>操作快捷键</h3><div class="keys"><span>← / →　切换项目</span><span>1 – 4　切换分栏</span><span>空格　语音简报</span><span>F　全屏</span><span>/　搜索</span><span>Z　放大插图</span><span>Esc　返回</span></div>'+
  '<h3>资料与授权</h3>'+files.map(f=>'<p class="source">'+link(f.url,'SCP-'+f.id)+'　'+f.author+'</p>').join('')+
  '<div class="credits">徽记依照 Far2 与 Aelanna 的 '+link('https://scp-wiki.wikidot.com/art:foundation-icons','SCP Foundation 标志')+' 重绘。档案改编及插图以 '+license+' 共享。<br>界面布局参考抖音「'+link('https://www.douyin.com/note/7719847466753162202','数字7 · UI界面设计（未上色）')+'」。<br>字体采用 Noto Serif SC、Barlow Condensed、IBM Plex Mono。'+(window.FONTS?'<details><summary>字体许可</summary><pre id="fontLicenses"></pre></details>':'')+'</div></div>');
 if(window.FONTS)$('#fontLicenses').textContent=window.FONTS;
}
let scale=1,pan=[0,0],drag=null;
function zoom(){
 const f=files[current];scale=1;pan=[0,0];
 openPanel('zoom','SCP-'+f.id+'　'+f.name,'<div class="canvas"><img draggable="false" src="'+src(f)+'" alt="'+f.name+'的放大插图"></div>'+
 '<div class="zoom-controls"><button data-action="minus" aria-label="缩小">'+icon('minus')+'</button><output id="percent">100%</output><button data-action="plus" aria-label="放大">'+icon('plus')+'</button><button data-action="reset">'+icon('reset')+'复位</button></div>');
 const canvas=$('.canvas');
 canvas.addEventListener('wheel',e=>{e.preventDefault();adjust(e.deltaY>0?-.25:.25,e.clientX,e.clientY)},{passive:false});
 canvas.addEventListener('pointerdown',e=>{
   if(e.button!==0)return;
   drag=[e.clientX,e.clientY,...pan];canvas.setPointerCapture(e.pointerId);
 });
 canvas.addEventListener('pointermove',e=>{
   if(!drag||!canvas.hasPointerCapture(e.pointerId))return;
   pan=[drag[2]+e.clientX-drag[0],drag[3]+e.clientY-drag[1]];transform();
 });
 canvas.addEventListener('pointerup',e=>{
   if(drag&&Math.hypot(e.clientX-drag[0],e.clientY-drag[1])<4)adjust(scale===1?1:1-scale,e.clientX,e.clientY);
   drag=null;
 });
 canvas.onpointercancel=()=>drag=null;
 transform();
}
function adjust(change,x,y){
 const before=scale;
 scale=Math.min(4,Math.max(1,scale+change));
 const box=$('.canvas').getBoundingClientRect();
 const offsets=x===undefined?[0,0]:[x-box.x-box.width/2,y-box.y-box.height/2];
 pan=pan.map((p,i)=>offsets[i]-(offsets[i]-p)*scale/before);
 transform();
}
function transform(){
 const canvas=$('.canvas'),img=canvas.querySelector('img');
 const lim=(img.offsetWidth*(scale-1))/2;
 pan=pan.map(n=>Math.max(-lim,Math.min(lim,n)));
 img.style.transform='translate('+pan[0]+'px,'+pan[1]+'px) scale('+scale+')';
 canvas.style.cursor=scale===1?'zoom-in':'grab';
 $('#percent').textContent=Math.round(scale*100)+'%';
 $('[data-action=minus]').disabled=scale===1;
 $('[data-action=plus]').disabled=scale===4;
}
async function fullscreen(){
 try{
  if(document.fullscreenElement)await document.exitFullscreen();else await document.documentElement.requestFullscreen();
 }catch{notify('当前窗口不支持全屏')}
}
document.addEventListener('fullscreenchange',()=>{
 const el=$('[data-action=fullscreen]'),on=!!document.fullscreenElement;
 el.innerHTML=icon(on?'shrink':'expand');
 el.setAttribute('aria-label',on?'退出全屏':'全屏');
 el.title=el.getAttribute('aria-label')+' (F)';
});
const actions={
 home:()=>{showSection(0);window.scrollTo({top:0,behavior:'instant'})},
 prev:()=>select(current-1),next:()=>select(current+1),
 search:()=>library('library',true),library:()=>library(),favorites:()=>library('favorites'),
 save:()=>save(),close:()=>modal.close(),clear:()=>{$('#query').value='';$('#filters button').click()},
 zoom,minus:()=>adjust(-.25),plus:()=>adjust(.25),reset:()=>adjust(1-scale),
 read,about,play,fullscreen,
 sound:()=>{sound=!sound;preferences.set('sound',sound);if(!sound)voice.pause();syncSound();notify(sound?'音效已开启':'音效已关闭')}
};
document.addEventListener('click',e=>{
 if(!e.target.closest('#terminal'))return;
 const btn=e.target.closest('button');
 if(!btn)return;
 const d=btn.dataset;
 if(!['sound','play'].includes(d.action))clickSound();
 if('section' in d)showSection(+d.section);
 if('select' in d){
  const fromIndex=modal.open;
  if(fromIndex)modal.close();
  select(+d.select,true,fromIndex);
  if(fromIndex||matchMedia('(max-width:700px)').matches)window.scrollTo(0,0);
 }
 if('flag' in d)save(+d.flag);
 if('filter' in d){
  $$('[data-filter]').forEach(n=>mark(n,n===btn));
  results();
 }
 actions[d.action]?.();
});
modal.addEventListener('click',e=>{if(e.target===modal) modal.close()});
modal.addEventListener('close',()=>{if(!modal.open){modal.replaceChildren();page='';drag=null}});
document.addEventListener('keydown',e=>{
 if($('#terminal').hidden)return;
 if(e.defaultPrevented||e.metaKey||e.ctrlKey||e.altKey||e.isComposing)return;
 if(modal.open){
  if(page==='zoom'&&['+','=','-','0'].includes(e.key)) adjust(e.key==='0'?1-scale:e.key==='-'?-.25:.25);
  return;
 }
 if(e.target.matches('input')&&e.key.startsWith('Arrow'))return;
 if(e.key===' '&&e.target.closest('button'))return;
 const keys={ArrowRight:actions.next,ArrowLeft:actions.prev,'/':actions.search,' ':play,z:zoom,f:fullscreen};
 const a=keys[e.key.toLowerCase()]||keys[e.key];
 if(a){e.preventDefault();a()}else if(/^[1-4]$/.test(e.key))showSection(Number(e.key)-1);
});
let start=null;
$('.exhibit').addEventListener('touchstart',e=>{start=e.touches.length===1?e.touches[0]:null},{passive:true});
$('.exhibit').addEventListener('touchend',e=>{
 if(!start)return;
 const end=e.changedTouches[0],dx=end.clientX-start.clientX;
 if(Math.abs(dx)>60&&Math.abs(dx)>1.7*Math.abs(end.clientY-start.clientY))select(current+(dx>0?-1:1));
 start=null;
});
if(!document.fullscreenEnabled)$('[data-action=fullscreen]').hidden=true;
window.Archive={
 icon,clickSound,fullscreen,
 setSound(value){sound=value;preferences.set('sound',sound);syncSound();if(!sound)voice.pause()},
 get sound(){return sound},
 get id(){return files[current].id},
 show(id){
   $('#terminal').hidden=false;
   const i=files.findIndex(f=>f.id===id);
   select(i<0?current:i,false,true);
 },
 hide(){voice.pause();if(modal.open)modal.close();$('#terminal').hidden=true}
};
init();
})();

