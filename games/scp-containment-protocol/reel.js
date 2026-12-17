// Instrument playback. All visible parts follow the same 12-second timebase.
window.installReel=(root,api)=>{
 const parts=[
  [4,'录音带','EV-15','无声频段','Site-15',[
    ['走带','磁带正在转动，耳机里没有声音。'],
    ['脉冲','示波器捕捉到三次等间隔的脉冲。'],
    ['倒转','电源已切断。两只卷轴同时反转。']]],
  [2,'指北针','CP-08','雾中回声','Area-12',[
    ['校准','林道入口，磁针与地图北向一致。'],
    ['偏转','踏入雾区后，指针开始绕轴旋转。'],
    ['锁定','雾散了。指针仍然对着林间那扇门。']]],
  [7,'怀表','EV-49','最后的访客','Site-19',[
    ['计时','走廊里的脚步声和秒针同步。'],
    ['停摆','有人推开了门。秒针停在午夜前一秒。'],
    ['回拨','访客离开后，表针退回到他出现之前。']]]
 ];
 let active=Math.max(0,parts.findIndex(p=>p[0]===api.arg)),t=0,last=0,playing=false,frame=0,chapter=-1,ctx,beat=-1;
 const {icon}=api;
 const pad=n=>String(n).padStart(2,'0');
 const sel=s=>root.querySelector(s);
 function pulse(hz){
  if(!window.Archive.sound||!window.AudioContext)return;
  try{
   ctx ||= new AudioContext();
   const osc=ctx.createOscillator(),gain=ctx.createGain(),now=ctx.currentTime;
   osc.frequency.value=hz;osc.type=active===2?'triangle':'sine';
   gain.gain.setValueAtTime(.032,now);gain.gain.exponentialRampToValueAtTime(.0001,now+(active===2?.049:.32));osc.connect(gain).connect(ctx.destination);osc.start();osc.stop(now+.36);
  }catch{}
 }
 function draw(){
  const [index,name,code,story,site,steps]=parts[active];
  root.innerHTML=`<div class="ev-screen">
   <div class="ev-info"><small>FIELD EVIDENCE　 /　 ${code}</small><h3>${name}</h3><p>${story}　·　${site}</p>
    <div class="ev-chapters">${steps.map(([title],i)=>`<button data-ev="chapter" data-id="${i}"><small>0${i+1}</small>${title}<small>00:${pad(i*4)}</small></button>`).join('')}</div>
   </div>
   <div class="ev-focus"><div class="ev-scope"><div class="ev-edge"></div><div class="ev-scanner"></div>${window.evidenceArt(index)}</div><p></p></div>
   <div class="ev-list">${parts.map(([idx,label],i)=>`<button data-ev="choose" data-id="${i}" aria-pressed="${i===active}"><small>0${i+1}</small>${window.evidenceArt(idx)}<b>${label}</b></button>`).join('')}</div>
   <div class="ev-transport"><button data-ev="toggle"></button><button data-ev="replay" title="从头播放" aria-label="从头播放">${icon('reset')}</button>
    <input type="range" aria-label="回放进度" min="0" max="12" step=".01" value="0"><output></output><span>空格　播放 / 暂停</span></div>
   </div>`;
  chapter=-1;beat=-1;t=0;setPlaying(true);update();
  sel('input').oninput=e=>{t=+e.target.value;update()};
 }
 function setPlaying(run){
  const b=sel('[data-ev=toggle]');
  playing=run;last=performance.now();cancelAnimationFrame(frame);
  b.innerHTML=icon(run?'pause':'play');
  b.title=run?'暂停':'播放';b.setAttribute('aria-label',b.title);
  if(run){if(t>=12)t=0;frame=requestAnimationFrame(loop)}
 }
 function update(){
  const i=Math.min(2,Math.floor(t/4)),step=Math.floor(t);
  if(chapter!==i){
   chapter=i;
   sel('.ev-focus p').textContent=parts[active][5][i][1];
   root.querySelectorAll('[data-ev=chapter]').forEach((el,n)=>el.setAttribute('aria-pressed',String(n===i)));
  }
  const stage=sel('.ev-scope');
  if(!active)stage.querySelectorAll('.ev-spool').forEach((el,j)=>el.setAttribute('transform','rotate('+(t<=8?t:16-t)*(j?116:155)+')'));
  if(active===1)stage.querySelector('.ev-needle').setAttribute('transform','rotate('+(i===0?Math.sin(t*5)*3:i===1?810*(.5-.5*Math.cos((t-4)*Math.PI/4)):810+Math.sin((t-8)*7)*16*Math.exp(8-t))+')');
  if(active===2)stage.querySelector('.ev-second').setAttribute('transform','rotate('+(4.7+6*(i===0?step-4:i===1?0:8-step))+')');
  const signal=!active&&i===1&&step<7;
  sel('.ev-scanner').style.opacity=signal?Math.exp((step-t)*4):.05;
  if(step!==beat&&playing){if(signal)pulse(734);if(active===2&&i!==1&&step<12)pulse(1050);if(active===1&&step%4===0)pulse(320);beat=step}
  stage.style.setProperty('--angle',t*30+'deg');
  sel('input').value=t;
  sel('output').textContent='00:'+pad(step)+' / 00:12';
 }
 function loop(now){
  t=Math.min(12,t+Math.max(0,(now-last)/1000));last=now;update();
  if(t===12)setPlaying(false);else frame=requestAnimationFrame(loop);
 }
 function click(e){
  const b=e.target.closest('[data-ev]');if(!b)return;
  const {ev,id}=b.dataset;
  if(ev==='choose'){active=+id;draw();return}
  if(ev==='chapter'||ev==='replay'){t=+id*4||0;setPlaying(true);update()}
  if(ev==='toggle')setPlaying(!playing);
 }
 function key(e){
  if(e.key===' '&&!e.repeat&&!document.querySelector('dialog[open]')){e.preventDefault();setPlaying(!playing)}
 }
 root.addEventListener('click',click);
 document.addEventListener('keydown',key);
 draw();
 return ()=>{cancelAnimationFrame(frame);ctx?.close();root.removeEventListener('click',click);document.removeEventListener('keydown',key)};
};

