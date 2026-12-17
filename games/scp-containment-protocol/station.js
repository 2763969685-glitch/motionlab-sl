(() => {
'use strict';
const $=s=>document.querySelector(s);
const station=$('#station'),overlay=$('#overlay'),archive=window.Archive;
const load=(key,d)=>{try{return JSON.parse(localStorage.getItem('scp-station-'+key))??d}catch{return d}};
const store=(key,d)=>{try{localStorage.setItem('scp-station-'+key,JSON.stringify(d))}catch{}};
const state=Object.assign({site:'Site-19',trips:[],target:'Site-15',visited:[],tracked:0,equipped:'',done:[],points:0,claims:[]},load('progress',{}));
const options=Object.assign({intro:true,motion:!matchMedia('(prefers-reduced-motion: reduce)').matches},load('prefs',{}));
const save=()=>store('progress',state);
const asset=name=>window.MEDIA?.[name]||'assets/'+name;
const art=id=>asset(id+'.webp');
const routes={
 archive:['收容档案','folder','A'],missions:['任务档案','overview','J'],bag:['随身背包','bag','B'],
 map:['站点地图','map','M'],comms:['通讯终端','phone','C'],forum:['内部论坛','forum','T'],
 events:['活动中心','badge','E'],profile:['研究员','user','P']
};
const tasks=[['无声频段','079','Site-15'],['雾中回声','','Area-12'],['最后的访客','049','Site-19']];
const sites={'Site-19':['研究站','hall'],'Site-15':['计算机设施','servers'],'Area-12':['林区观测哨','forest']};
const awards=[
 ['入职留档','查阅第一份收容档案',()=>[state.visited.length,1],30,'folder'],
 ['站点巡查','搭乘专列到达全部三座站点',()=>[state.trips.length,3],80,'map'],
 ['档案专员','查阅全部六份收容档案',()=>[state.visited.length,6],120,'badge'],
 ['午夜交接','完成全部三项外勤任务',()=>[state.done.length,3],180,'shield']
];
const paths={
  bag:'M8 5V3a1 1 0 0 1 1-1h6a1 1 0 0 1 1 1v2M4 10a5 5 0 0 1 5-5h6a5 5 0 0 1 5 5v10a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2zM7 22v-7h10v7M10 9.5h4M2 14v5m20-5v5',
  map:'M2 5l7-2 6 3 7-2v15l-7 2-6-3-7 2zM9 3v15m6-12v15',
  phone:'M7 2h10q2 0 2 2v16q0 2-2 2H7q-2 0-2-2V4q0-2 2-2M10 5h4M11 19h2',
  forum:'M3 4h18v13H10l-6 4v-4H3zM7 9h10M7 12h6',
  badge:'M8 15l-1 7 5-3 5 3-1-7M19 9a7 7 0 1 1-14 0 7 7 0 0 1 14 0ZM12 6l3 3-3 3-3-3z',
  hub:'M2 11l10-9 10 9M5 9v12h5v-7h4v7h5V9',
  settings:'M3 7h4m5 0h9M3 17h9m5 0h4M12 7a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0Zm5 10a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0Z',
  dial:'M21.5 12a9.5 9.5 0 1 1-19 0 9.5 9.5 0 1 1 19 0ZM12 3v5m0 8v5M3 12h5m8 0h5M12 9l3 3-3 3-3-3z',
  point:'M12 2l9 5v10l-9 5-9-5V7ZM12 7l5 5-5 5-5-5z',
  check:'M4 12l5 5L20 6'
};
const icon=k=>paths[k]?`<svg aria-hidden="true" viewBox="0 0 24 24" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" fill="none"><path d="${paths[k]}"/></svg>`:archive.icon(k);
const seal=()=>$('.seal').outerHTML.replaceAll('prong','app-arrow-'+(++sealIndex)).replace('class="seal"','class="st-seal"');
let sealIndex=0, page='',dispose=null,history=[],noticeTimer,opening=null;
const goBtn=(key,html,cls='',hint='')=>`<button class="${cls}" data-route="${key}" ${hint?'title="'+hint+'" aria-label="'+hint+'"':''}>${html}</button>`;
const ctrl=(key,label,symbol)=>`<button class="st-ctrl" data-do="${key}" aria-label="${label}" title="${label}">${icon(symbol)}</button>`;
function toast(msg){
 const el=$('#notice');el.textContent=msg;el.classList.add('st-on');
 clearTimeout(noticeTimer);noticeTimer=setTimeout(()=>el.classList.remove('st-on'),2100);
}
const stTitle='收容协议';
const api={state,save,art,icon,go,toast};
document.addEventListener('filevisit',e=>{
 if(!state.visited.includes(e.detail)){state.visited.push(e.detail);save()}
});
function controls(){
 return `<div class="st-controls">${ctrl('sound','声音',archive.sound?'loud':'mute')}${document.fullscreenEnabled?ctrl('full','切换全屏','expand'):''}${ctrl('prefs','系统设置','settings')}</div>`;
}
function refreshControls(){
 document.querySelectorAll('[data-do=sound]').forEach(el=>{
  const enabled=opening?!opening.muted:archive.sound;
  el.innerHTML=icon(enabled?'loud':'mute');
  el.title=enabled?'静音':'开启声音';el.setAttribute('aria-label',el.title);
 });
}
function muted(){
 const on=opening?opening.muted:!archive.sound;
 if(opening){opening.muted=!on;opening.volume=.72}
 archive.setSound(on);refreshControls();
}
function intro(replay){
 station.innerHTML=`<div class="st-movie"><video playsinline preload="auto" aria-label="收容协议开场动画"></video>
 <div class="st-movie-bar">${ctrl('sound','开启声音','mute')}${ctrl('hold','暂停','pause')}
 <button data-route="title" class="st-skip">跳过 ${icon('right')}</button></div><div class="st-meter"></div></div>`;
 const v=opening=station.querySelector('video');
 v.src=asset('opening.mp4');v.muted=!replay||!archive.sound;v.volume=.72;
 refreshControls();
 const finish=()=>{if(opening===v)go('title')};
 v.onended=finish;v.onerror=finish;
 v.ontimeupdate=()=>{if(opening===v) $('.st-meter').style.transform='scaleX('+(v.currentTime/v.duration||0)+')'};
 v.onplay=v.onpause=()=>{
  if(opening!==v)return;
  const btn=$('[data-do=hold]');
  btn.innerHTML=icon(v.paused?'play':'pause');btn.title=v.paused?'继续播放':'暂停';btn.setAttribute('aria-label',btn.title);
 };
 v.play().catch(()=>{v.muted=true;refreshControls();v.play().catch(finish)});
 return ()=>{opening=null;v.onended=v.onerror=v.onpause=v.onplay=v.ontimeupdate=null;v.pause();v.removeAttribute('src');v.load()};
}
function title(){
 station.innerHTML=`<div class="st-title">
   <div class="st-cover" style="background-image:url('${art('eye')}')"></div>
   <div class="st-identity">${seal()}<div>SCP 基金会<small>SCP FOUNDATION</small></div></div>${controls()}
   <div class="st-lettering"><div class="st-logo">收容协议</div><div class="st-tagline">SCP　/　CONTAINMENT PROTOCOL</div></div>
   <div class="st-start">${goBtn('home','<i></i>进入终端<i></i>','st-launch')}<div class="st-entry-note">SECURE　·　CONTAIN　·　PROTECT</div></div>
   <div class="st-base">${goBtn('intro',icon('play')+'重播开场')}${goBtn('archive',icon('folder')+'直达档案')}</div>
 </div>`;
}
const taskHint=()=>{
 const n=state.tracked,[name,id,target]=tasks[n];
 const read=id?state.visited.includes(id):state.equipped==='手电筒';
 const msg=state.done.includes(n)?(state.done.length===3?'外勤任务全部完成':'任务完成，选择下一项'):!read?(id?'查阅 SCP-'+id+' 档案':'装备手电筒'):!state.trips.includes(target)?(target==='Site-19'?'返回 ':'前往 ')+target:'返回任务档案提交';
 return `<small><b>外勤任务</b>　OP–0${n+1}</small><strong>${name}</strong><span>${icon('dial')}${msg}${icon('right')}</span>`;
};
function radar(){
 return `<svg class="st-radar" viewBox="-70 -70 140 140" fill="none">
 <defs><clipPath id="st-lens"><circle r="54"/></clipPath></defs>
 <circle r="61" fill="#0c0d0fcc" stroke="#dededeb0"/><circle r="57" stroke="#eee" stroke-width="2" stroke-dasharray="1 2.97"/>
 <g clip-path="url(#st-lens)" stroke="#eee" stroke-width=".8"><g transform="rotate(-24)" fill="#eee3">
 <path d="M-60-42h28V2h-28ZM-26-52h42v24h-42ZM-26-21H6V6h-32ZM12-21h34V7H12ZM-60 16h36v32h-36ZM-17 13h24v48h-24ZM15 15h43v40H15Z"/>
 <path d="M-42-39v25h10m6-23H4v8M-13-21v14h-13m58-13V6m-19-10h17m0 22v16h-15M-44 33h19m9-7H6M-70 10H62M10-58V67" fill="none"/>
 </g><circle r="52" stroke="#eee9"/><path class="st-radar-scan" d="M0 0L-10-55A60 60 0 0 1 38-40Z" fill="#fff2" stroke="none"/></g>
 <path fill="#c03a2e" stroke="#fff" d="M1-9 6 6 0 3-6 6Z" transform="rotate(32)"/>
 <text y="-63" font-family="var(--mono)" font-size="10" text-anchor="middle" fill="#fff">N</text></svg>`;
}
function home(){
 const unread=8-(state.mail?.inbox?.length||0)-(state.mail?.read?.length||0);
 const [label,img]=sites[state.site];
 const dock=Object.entries(routes).slice(0,7).map(([k,[name,symbol,key]])=>goBtn(k,`<span>${icon(symbol)}${k==='comms'&&unread>0?'<i>'+unread+'</i>':''}</span><b>${name}</b><kbd>${key}</kbd>`,'st-dock-item')).join('');
 station.innerHTML=`<div class="st-home" data-room="${img}" style="--scene:url('${art(img)}')">
 <div class="st-top">
 ${goBtn('profile',seal()+'<div><b>渡鸦</b> <em>LV. 4</em><small>研究员　/　RA–0719</small></div>','st-user')}
 <div class="st-status">${goBtn('points',icon('point')+state.points+'<span>功绩点</span>','st-money')}<time></time>${controls()}</div>
 </div>
 ${goBtn('map',radar()+'<small>'+state.site+' · '+label+'</small>','st-position')}
 ${goBtn('missions',taskHint(),'st-tracked')}
 <div class="st-pins">
  ${goBtn('archive','<i></i><span>收容档案</span>','st-pin st-doc')}
  ${goBtn('map','<i></i><span>联运站台</span>','st-pin st-door')}
  ${goBtn('bag','<i></i><span>装备柜</span>','st-pin st-locker')}
 </div>
 <div class="st-bottom">
  <div class="st-bottom-cap"><span>${icon('shield')}${state.site.toUpperCase()}<small>　/　${label}</small></span><button data-do="wheel">${icon('dial')}快捷轮盘<kbd>Tab</kbd></button></div>
  <div class="st-dock">${dock}</div>
 </div></div>`;
 const time=$('.st-status time');
 function tick(){time.textContent=new Date().toTimeString().slice(0,5)}tick();
 const interval=setInterval(tick,15000);return ()=>clearInterval(interval);
}
function shell(key){
 const [label,symbol]=routes[key]||(key==='reel'?['证物特写','play']:['功绩记录','point']);
 const bar=Object.entries(routes).slice(0,5).map(([k,[label,i]])=>goBtn(k,icon(i)+label.slice(-2).replace('档案',k==='missions'?'任务':'档案').replace('终端','通讯'),'st-tab'+(k===key?' st-active cut':''))).join('');
 station.innerHTML=`<div class="st-sheet">
 <div class="st-heading">
   <button data-do="back" title="返回上一页" aria-label="返回上一页">${icon('left')}</button>
   <h2>${icon(symbol)}${label}</h2><div class="st-tabs">${bar}</div>
   <div class="st-heading-end">${goBtn('home',icon('hub')+'<span>控制室</span>','st-hub','控制室')}${ctrl('prefs','设置','settings')}</div>
 </div>
 <div class="st-area"></div></div>`;
 return $('.st-area');
}
function profile(root){
 const title=['研究员','收容部','四级许可'];
 root.innerHTML=`<div class="st-personnel">
 <div class="st-card">
 <div class="st-pass">${seal()} <div>SCP 基金会<small>SECURITY CLEARANCE</small></div><b>4</b></div>
 <div class="st-photo">${icon('user')}<small>RA–0719</small></div><strong>渡鸦</strong>
 <p>${title.join('　/　')}</p><div class="st-code"></div><small>PERSONNEL IDENTIFICATION</small>
 </div>
 <div class="st-profile-data"><h3>人员档案</h3>
 ${[['所属站点','Site-19'],['当前位置',state.site+' · '+sites[state.site][0]],['随身装备',state.equipped||'未装备'],['调阅档案',state.visited.length+' / 6'],['外勤任务',state.done.length+' / 3'],['累计功绩',state.points+' 点']].map(([k,v])=>`<div><span>${k}</span><b>${v}</b></div>`).join('')}
 <div>${goBtn('points','功绩记录 '+icon('arrow'),'st-black cut')}${goBtn('bag','管理装备 '+icon('arrow'),'st-black cut')}</div>
 </div></div>`;
}
function events(root){
 root.innerHTML=`<div class="st-events">
 <div class="st-poster" style="background-image:linear-gradient(transparent 5%,#09090911 34%,#090909 85%),url('${art('eye')}')"><div><small>OPERATION　/　01</small><h3>夜班观察员</h3><p>记录异常，完成巡查，提交外勤报告。</p>${goBtn('missions','查看任务 '+icon('arrow'))}</div></div>
 <div class="st-achieve"><div><h3>行动记录</h3>${goBtn('points',icon('point')+state.points+' 点 '+icon('right'))}</div>
 ${awards.map(([name,desc,progress,points,symbol],i)=>{
  const [n,goal]=progress(),claimed=state.claims.includes(i),ready=n>=goal&&!claimed;
  return `<div class="st-goal">${icon(symbol)}<div><strong>${name}</strong><p>${desc}　${Math.min(n,goal)}/${goal}</p><i style="--pct:${Math.min(100,100*n/goal)}%"></i></div>
  <button data-award="${i}" ${ready?'class="st-black cut"':'disabled'}>${claimed?'已领取':(ready?'领取 ':'')+'+'+points}</button></div>`;
 }).join('')}</div></div>`;
}
function points(root){
 const entries=state.done.map(n=>[tasks[n][0],[100,150,200][n],'任务回执']).concat(state.claims.map(i=>[awards[i][0],awards[i][3],'行动记录']));
 root.innerHTML=`<div class="st-points"><div class="st-pass">${seal()}<div>个人功绩<small>MERIT RECORD　 /　 RA–0719</small></div><b>${state.points}</b></div>
 <div class="st-ledger">${entries.length?entries.map(([title,amt,tag])=>`<div><small>${tag}</small>${title}<b>+ ${amt}</b></div>`).join(''):'<p>暂无记录。提交任务或完成活动目标后，功绩会记入这里。</p>'}</div>
 <div class="st-ledger-btn">${goBtn('missions','任务档案 '+icon('arrow'),'st-black cut')}${goBtn('events','活动中心 '+icon('arrow'),'st-black cut')}</div></div>`;
}
function popup(name){
 if(overlay.open)overlay.close();
 overlay.className='st-'+name;
 if(name==='wheel'){
  const list=Object.entries(routes);
  overlay.innerHTML=`<div class="st-orbit">${list.map(([k,[label,i,key]],n)=>goBtn(k,icon(i)+label+'<small>'+key+'</small>','st-orbit-item')).join('')}<button data-do="cancel" class="st-wheel-centre">${seal()}关闭</button></div>`;
  overlay.querySelectorAll('.st-orbit-item').forEach((el,n)=>{el.style.left=50+Math.sin(n*Math.PI/4)*37+'%';el.style.top=50-Math.cos(n*Math.PI/4)*37+'%'});
 }else{
  const toggle=(id,label,on)=>`<button class="st-setting" data-option="${id}" aria-pressed="${on}">${label}<b>${on?'开启':'关闭'}</b></button>`;
  overlay.innerHTML=`<div class="st-prefbox"><div><h2>系统设置</h2>${ctrl('cancel','关闭','close')}</div>
    ${toggle('sound','界面音效',archive.sound)}${toggle('intro','启动时播放开场',options.intro)}${toggle('motion','界面动效',options.motion)}
    <div class="st-prefactions">${goBtn('intro',icon('play')+'重播开场')}${goBtn('title',icon('reset')+'标题画面')}</div>
    <small>进度保存在本机浏览器。按 Esc 返回，控制室内按 Tab 打开快捷轮盘。</small></div>`;
 }
 overlay.showModal();
}
function back(){
 if(overlay.open)return overlay.close();
 if(page==='intro')return go('title');
 if(page==='title')return;
 if(page==='home')return popup('prefs');
 const last=history.pop()||['home'];go(last[0],last[1],true);
}
$('#archive-back').addEventListener('click',back);
function go(key,arg,reverse=false){
 if(overlay.open)overlay.close();
 if(key==='home'||key==='title'||key==='intro')history=[];
 else if(!reverse&&page!==key){
   if(history.at(-1)?.[0]===key)history.pop();
   else history.push([page,page==='archive'?archive.id:api.arg]);
   if(history.length>10)history.shift();
 }
 dispose?.();dispose=null;
 station.replaceChildren();
 station.hidden=key==='archive';
 archive.hide();
 page=key;api.arg=key==='forum'?'forum':arg;
 document.body.dataset.screen=key;
 document.title=(routes[key]?.[0]||({home:'控制室',points:'功绩记录',reel:'证物特写'})[key]||stTitle)+' · SCP 基金会';
 if(key==='archive'){
   const prev=history.at(-1)?.[0];
   const label='返回'+(routes[prev]?.[0]||({title:'标题画面'})[prev]||'控制室');
   $('#archive-back').title=label;$('#archive-back').setAttribute('aria-label',label);
   archive.show(arg);
 }else if(key==='intro')dispose=intro(arg==='replay');
 else if(key==='title')title();
 else if(key==='home')dispose=home();
 else {
   const root=shell(key);
   const installer={missions:window.installMissions,bag:window.installBag,comms:window.installComms,forum:window.installComms,map:window.installMap,reel:window.installReel,profile,points,events}[key];
   dispose=installer(root,api);
 }
 refreshControls();
 window.scrollTo(0,0);
}
document.addEventListener('click',e=>{
 const b=e.target.closest('button');
 if(e.target===overlay){overlay.close();return}
 if(!b||b.closest('#terminal'))return;
 const d=b.dataset;
 if(!['sound','hold'].includes(d.do))archive.clickSound();
 if(d.route)return go(d.route,d.route==='intro'?'replay':undefined);
 if(d.do){
  const fn={sound:muted,full:archive.fullscreen,prefs:()=>popup('prefs'),cancel:()=>overlay.close(),back,wheel:()=>popup('wheel'),hold:()=>opening.paused?opening.play():opening.pause()};
  return fn[d.do]?.();
 }
 if(d.option){
  const k=d.option;
  if(k==='sound')muted();else options[k]=!options[k];
  const value=k==='sound'?archive.sound:options[k];
  b.querySelector('b').textContent=value?'开启':'关闭';b.setAttribute('aria-pressed',value);
  store('prefs',options);document.body.classList.toggle('st-still',!options.motion);
 }
 if(d.award!==undefined){
   const i=Number(d.award),[n,total]=awards[i][2]();
   if(n<total||state.claims.includes(i))return;
   state.claims.push(i);state.points+=awards[i][3];save();
   events($('.st-area'));toast('已记入 '+awards[i][3]+' 功绩点');
 }
});
document.addEventListener('keydown',e=>{
 if(e.defaultPrevented||e.isComposing||e.altKey||e.metaKey||e.ctrlKey||e.repeat||e.target.matches('input,textarea,select,[contenteditable]'))return;
 if(document.querySelector('dialog[open]:not(#overlay)'))return;
 if(e.key==='Escape'){e.preventDefault();return back()}
 if(overlay.open&&!overlay.classList.contains('st-wheel'))return;
 if(e.key==='Enter'&&e.target.closest('button'))return;
 if(page==='intro'&&[' ','Enter'].includes(e.key)){e.preventDefault();go('title');return}
 if(page==='title'&&e.key==='Enter')return go('home');
 if(page==='home'){
  if(e.key==='Tab'){e.preventDefault();return overlay.open?overlay.close():popup('wheel')}
  const route=Object.keys(routes).find(k=>routes[k][2]===e.key.toUpperCase());
  if(route)go(route);
 }
 if(e.key.toLowerCase()==='f'&&page!=='archive')archive.fullscreen();
});
document.body.classList.toggle('st-still',!options.motion);
go(options.intro&&options.motion?'intro':'title');
})();
