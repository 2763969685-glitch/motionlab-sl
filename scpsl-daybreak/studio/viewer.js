'use strict';
function parseFlight(buffer){
  const d=new DataView(buffer);
  let cursor=0;
  const byte=()=>d.getUint8(cursor++);
  function number(){const r=d.getUint32(cursor,true);cursor+=4;return r}
  function f(){const r=d.getFloat32(cursor,true);cursor+=4;if(!Number.isFinite(r))throw Error('三维数据异常');return r}
  const v3=()=>[f(),f(),f()], q4=()=>[f(),f(),f(),f()];
  if(number()!==0x37304244||number()!==16||number()!==540||number()!==30)throw Error('放映数据版本不匹配');
  const rigs=[];
  for(let i=0;i<16;i++){
    const count=number(),parts=[],poses=[];
    if(count<1||count>160)throw Error('组尺寸异常');
    for(let j=0;j<count;j++){
      const shape=byte(),rgb=number(),p=v3(),s=v3(),q=q4();
      if(shape>3||s.some(x=>x<=0)||Math.abs(Math.hypot(...q)-1)>.001)throw Error('几何异常');
      parts.push({shape,rgb,p,s,q})
    }
    for(let j=0;j<540;j++)poses.push({on:byte(),p:v3(),q:q4()});
    rigs.push({parts,poses})
  }
  if(cursor!==d.byteLength)throw Error('放映数据长度不匹配');
  return rigs;
}
function startPlayer(){
 const $=s=>document.getElementById(s),film=$('film'),view=$('view'),seek=$('seek');
 const chapters=Array.from(document.querySelectorAll('.chapter')),legend=['七号发射舱','轮回轨道站','地表接驳区','破晓航线'];
 let mode=false,player=null,raf=0,initial=true;
 const speeds=[.5,1,1.5];let speedIdx=1;
 const say=s=>{$('status').textContent=s;$('status').hidden=!s};
 const bytes=()=>Uint8Array.from(atob($('binary').textContent.trim()),c=>c.charCodeAt(0)).buffer;
 function setup(){
   const E=OrbitalEngine, data=parseFlight(bytes()),scene=new E.Scene(), cam=new E.PerspectiveCamera(2*Math.atan(1/1.88)*180/Math.PI,40/17,.035,240);
   const renderer=new E.WebGLRenderer({canvas:view,alpha:false,antialias:true});
   renderer.setClearColor(0x060d16);
   const light=new E.DirectionalLight(0xffe1bf,2.1); light.position.set(5,7,3);
   const rim=new E.DirectionalLight(0x71ceff,2.0);rim.position.set(-3,4,-9);
   scene.add(light,rim,new E.HemisphereLight(0xc7ebff,0x8e94b0,1.45));
   const world=new E.Group();world.scale.z=-1;scene.add(world);
   const shapes=[new E.BoxGeometry(),new E.SphereGeometry(.5,48,32),new E.CylinderGeometry(.5,.5,1,32)];
   const mat=new E.MeshStandardMaterial({roughness:.58,metalness:.14});
   const pointLights=[];
   for(const group of data){
     const node=group.node=new E.Group();world.add(node);
     group.meshCount=0;
     shapes.forEach((geometry,i)=>{
       const parts=group.parts.filter(p=>p.shape===i);
       if(!parts.length)return;
       group.meshCount+=parts.length;
       const m=new E.InstancedMesh(geometry,mat,parts.length);
       parts.forEach(({p,s,q,rgb},k)=>{
         m.setMatrixAt(k,new E.Matrix4().compose(new E.Vector3(...p),new E.Quaternion(...q),new E.Vector3(...s)));
         m.setColorAt(k,new E.Color(rgb));
       });
       m.frustumCulled=false;
       node.add(m);
     });
     group.parts.filter(p=>p.shape===3).forEach(({p,s,rgb})=>{
       const pl=new E.PointLight(rgb,Math.min(6,s[1]*1.15),s[0],1.4);
       pl.position.set(...p);
       node.add(pl);
       pointLights.push(pl);
     });
   }
   const controls=new E.OrbitControls(cam,view);
   controls.enableDamping=false;controls.enablePan=false;controls.minDistance=.5;controls.maxDistance=55;
   let lightsOn=true;
   function draw(){renderer.render(scene,cam)}
   function setPreset(kind){
     ['cab','top','side'].forEach(k=>$('cam-'+k).setAttribute('aria-pressed',String(k===kind)));
     cam.up.set(0,1,0);
     if(kind==='cab'){cam.position.set(0,0,0);controls.target.set(0,0,-5);}
     else if(kind==='top'){cam.position.set(0,16,4);controls.target.set(0,0,-14);}
     else{cam.position.set(16,4,-4);controls.target.set(0,0,-14);}
     controls.update();draw();
   }
   function home(){setPreset('cab')}
   function resize(){
     if(!mode)return;
     renderer.setPixelRatio(Math.min(2,window.devicePixelRatio||1));
     renderer.setSize(Math.max(1,view.clientWidth),Math.max(1,view.clientHeight),false);
     draw();
   }
   function frame(time){
     const ix=Math.max(0,Math.min(539,Math.floor(time*30+.0001)));
     let activeGroups=0, visibleParts=0;
     for(const rig of data){
       const state=rig.poses[ix],node=rig.node;
       node.visible=!!state.on;
       if(node.visible){
         activeGroups++;
         visibleParts+=rig.meshCount;
         node.position.set(...state.p);
         node.quaternion.set(...state.q);
       }
     }
     $('hud').textContent=`F${String(ix+1).padStart(3,'0')} / 540 · 活跃组 ${activeGroups}/16 · 可见件 ${visibleParts}`;
     draw();
   }
   controls.addEventListener('change',draw);
   window.addEventListener('resize',resize);
   new ResizeObserver(resize).observe(view);
   $('reset').onclick=home;
   $('cam-cab').onclick=()=>setPreset('cab');
   $('cam-top').onclick=()=>setPreset('top');
   $('cam-side').onclick=()=>setPreset('side');
   $('lamps').onclick=()=>{
     lightsOn=!lightsOn;
     pointLights.forEach(pl=>{pl.visible=lightsOn});
     $('lamps').setAttribute('aria-pressed',String(lightsOn));
     draw();
   };
   $('lines').onclick=()=>{mat.wireframe=!mat.wireframe;$('lines').setAttribute('aria-pressed',String(mat.wireframe));draw()};
   home();
   return {frame,resize,home};
 }
 function refresh(){
   const t=Math.min(18,film.currentTime||0);
   seek.value=t;
   $('clock').textContent='00:'+t.toFixed(1).padStart(4,'0')+' / 00:18';
   const i=t<4.8?0:t<11.7?1:t<15.8?2:3;
   $('where').textContent=legend[i];
   chapters.forEach((b,j)=>b.setAttribute('aria-current',String(i===j)));
   if(mode&&player)player.frame(t);
 }
 function tick(){refresh();if(!film.paused&&!film.ended)raf=requestAnimationFrame(tick)}
 function sync(){
   cancelAnimationFrame(raf);
   $('symbol').setAttribute('d',film.paused?'M5 3v18l16-9z':'M5 4h5v16H5zM14 4h5v16h-5z');
   $('big').hidden=!film.paused||mode||(!initial&&!film.ended);tick()
 }
 function jump(t){initial=false;film.currentTime=Math.max(0,Math.min(17.999,t));sync()}
 function select(want){
   try{
     if(want&&!player)player=setup();
     mode=want;view.hidden=!mode;$('tools').hidden=!mode;$('hud').hidden=!mode;
     $('movie').setAttribute('aria-pressed',String(!mode));$('model').setAttribute('aria-pressed',String(mode));
     $('help').textContent=mode?'拖动旋转，滚轮缩放，R 键复位视角。此视图直接使用插件几何、点光与逐帧姿态。':'空格播放/暂停，左右方向键或 ,/. 逐帧，M 静音。切换「3D 结构」可自由旋转与检视实景结构。';
     if(mode){if(initial||film.ended)jump(6.1);player.resize()}
     say('');sync()
   }catch(e){say('此设备无法启动 3D 视图。请启用 WebGL 2 或切回成片。');console.warn(e)}
 }
 async function toggle(){
   initial=false;
   try{if(film.paused){if(film.ended||film.currentTime>17.99)film.currentTime=0;await film.play()}else film.pause()}
   catch(e){say('浏览器未能播放内嵌影片，请打开随包的 MP4。')}
 }
 $('play').onclick=$('big').onclick=film.onclick=toggle;
 $('model').onclick=()=>select(true);$('movie').onclick=()=>select(false);
 $('speed').onclick=()=>{speedIdx=(speedIdx+1)%speeds.length;film.playbackRate=speeds[speedIdx];$('speed').textContent=speeds[speedIdx].toFixed(1)+'×'};
 $('mute').onclick=()=>{film.muted=!film.muted;$('waves').setAttribute('d',film.muted?'M16 9l6 6M16 15l6-6':'M16 8q4 4 0 8M19 5q7 7 0 14')};
 $('full').onclick=async()=>{try{if(document.fullscreenElement)await document.exitFullscreen();else await $('player').requestFullscreen()}catch(e){say('请使用浏览器的全屏功能。')}};
 seek.oninput=()=>jump(+seek.value);
 chapters.forEach(b=>b.onclick=()=>jump(+b.dataset.time));
 for(const ev of ['pause','play','ended','seeked','loadedmetadata'])film.addEventListener(ev,sync);
 film.addEventListener('error',()=>say('请用支持 WebM 的新版浏览器打开，或直接播放随包的 MP4。'));
 document.addEventListener('visibilitychange',()=>{if(document.hidden)film.pause()});
 document.addEventListener('keydown',e=>{
   if(e.ctrlKey||e.metaKey||e.altKey)return;
   if(e.code==='Space'&&e.target.tagName!=='BUTTON'){e.preventDefault();toggle()}
   if(e.code==='ArrowLeft'||e.code==='ArrowRight'||e.key===','||e.key==='.'){e.preventDefault();film.pause();jump((Math.round(film.currentTime*30)+(e.code==='ArrowLeft'||e.key===','?-1:1))/30)}
   if((e.key==='r'||e.key==='R')&&mode&&player){e.preventDefault();player.home()}
   if(e.key==='m'||e.key==='M'){$('mute').click()}
 });
 sync()
}
if(typeof document!=='undefined')startPlayer();
else if(typeof module!=='undefined')module.exports={parseFlight};
