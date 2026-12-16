import * as T from 'three';
import {RoomEnvironment} from 'three/examples/jsm/environments/RoomEnvironment.js';
const $=s=>document.querySelector(s), data=JSON.parse($('#assets').textContent), stage=$('#view');
const renderer=new T.WebGLRenderer({antialias:true,alpha:false,powerPreference:'low-power'});
renderer.setPixelRatio(Math.min(1.65,devicePixelRatio));
stage.appendChild(renderer.domElement);
const camera=new T.PerspectiveCamera(45,2,.1,310);
const scene=new T.Scene(), env=new T.PMREMGenerator(renderer), room=new RoomEnvironment();
scene.environment=env.fromScene(room,.04).texture;env.dispose();room.dispose();
const geos={0:new T.SphereGeometry(.5,24,17),2:new T.CylinderGeometry(.5,.5,2,20),3:new T.BoxGeometry()};
const mats=new Map(),rad=Math.PI/180;
function create(a,sky){
    const group=new T.Group();
    for(const [type,c,x,y,z,rx,ry,rz,sx,sy,sz] of a){
        const key=(sky?'sky':'coat')+c;
        const bright=['#5cf3ff','#f3fbff'].includes(c);
        if(!mats.has(key))mats.set(key,sky?(type===0?new T.MeshLambertMaterial({color:c,emissive:c,emissiveIntensity:.32}):new T.MeshBasicMaterial({color:c})):new T.MeshStandardMaterial({color:c,roughness:.36,metalness:.28,emissive:bright?c:0,emissiveIntensity:.56}));
        let part=new T.Mesh(geos[type],mats.get(key));
        part.position.set(x,y,-z);part.rotation.set(-rx*rad,-ry*rad,rz*rad,'YXZ');part.scale.set(sx,sy,sz);
        group.add(part);
    }
    return group
}
const skies=data.skies.map(x=>create(x,true)),planes=data.planes.map(x=>create(x,false));
const key=new T.DirectionalLight(),fill=new T.HemisphereLight(),edge=new T.DirectionalLight();
key.position.set(-5,9,8);edge.position.set(7,5,-7);
const world=new T.Group(),body=new T.Group(),wet=new T.Group();
scene.add(world,key,fill,edge,body,wet);
let seed=6379;
const rnd=()=>((seed=(Math.imul(seed,1664525)+1013904223)>>>0)/4294967296);
const line=new T.MeshBasicMaterial({color:0xc7eaff,transparent:true,opacity:.42,depthWrite:false});
for(let j=0;j<6;j++){
    let group=new T.Group();group.rotation.z=.074+rnd()*.02;wet.add(group);
    let a=rnd()*6.28;
    for(let k=0;k<12;k++){
        a+=2.399963+rnd()*.35;
        const r=7.5*Math.sqrt((k+.25+.75*rnd())/12);
        const lineObj=new T.Mesh(geos[3],line);
        lineObj.position.set(Math.cos(a)*r,rnd()*3.6-1.8,Math.sin(a)*r);
        const w=.0135+.012*r/7.5+.004*rnd();
        lineObj.scale.set(w,.21+.2*r/7.5+.31*rnd(),w);group.add(lineObj);
    }
    group.userData={start:(j*.618034%1)*8.4,v:9*(.91+.18*rnd()),x:3*rnd()-1.5,z:3*rnd()-1.5};
}
let storm=false,paused=matchMedia('(prefers-reduced-motion:reduce)').matches,pick=5;
let az=.79,pitch=.512,active=true,clock=0,last=0;
const btn=$('#play');
function layout(){
    const w=stage.clientWidth,h=stage.clientHeight;
    renderer.setSize(w,h,false);camera.aspect=w/h;
    camera.fov=camera.aspect<1.48?50:43;camera.updateProjectionMatrix();
    const zoom=Math.max(1,1.56/camera.aspect);
    camera.position.set(0,6.65,16.8*zoom);camera.lookAt(0,4.5,0);
    world.position.set(0,0,10);body.position.set(.36,3.6,0);wet.position.copy(camera.position);wet.position.z-=4.8;
    draw()
}
function draw(){
    body.rotation.set(pitch-.22,-az,0,'YXZ');
    for(const g of wet.children){
        const d=g.userData;
        const y=5.4-((d.start+clock*d.v)%8.4);
        g.position.set(d.x-y*.074,y-1,d.z);
    }
    renderer.render(scene,camera)
}
let raf=0;
function frame(ms){
    raf=0;if(!storm||paused||!active)return;
    if(ms-last>40){clock+=Math.min(ms-last,85)*.001;last=ms;draw()}
    raf=requestAnimationFrame(frame)
}
function animate(){
    btn.hidden=!storm;btn.textContent=paused?'播放雨效':'暂停雨效';
    if(active&&storm&&!paused&&!raf)raf=requestAnimationFrame(frame);
}
function change(next){
    storm=next;
    world.clear();world.add(skies[Number(storm)]);
    body.clear();body.add(planes[pick]);
    scene.background=new T.Color(storm?0x101f37:0x80c9ff);
    scene.environmentIntensity=storm?.26:.72;
    key.color.set(storm?0xabcfff:0xfff7ed);key.intensity=storm?1.13:2.42;
    edge.color.set(storm?0x559cff:0xb4eaff);edge.intensity=storm?2.31:1.29;
    fill.color.set(storm?0x5286c5:0xe9f7ff);fill.groundColor.set(storm?0x141c38:0x8da7c4);fill.intensity=storm?.62:.91;
    wet.visible=storm;
    $('#day').setAttribute('aria-pressed',!storm);
    $('#night').setAttribute('aria-pressed',storm);
    $('#kind').value=pick;
    $('#readout').textContent=storm?(pick%4===1?'侦察机可为同队共享 4 秒方位':'雨幕遮蔽远机，等待同队侦察'):'日光与云层反射补光';
    draw();animate()
}
btn.onclick=()=>{paused=!paused;animate()};
$('#day').onclick=()=>change(false);$('#night').onclick=()=>change(true);
$('#kind').onchange=e=>{pick=Number(e.target.value);change(storm)};
let drag=false,ox=0,oy=0;
stage.onpointerdown=e=>{drag=true;stage.setPointerCapture(e.pointerId);ox=e.clientX;oy=e.clientY};
stage.onpointermove=e=>{if(drag){az-=(e.clientX-ox)*.013;pitch=T.MathUtils.clamp(pitch+(e.clientY-oy)*.008,-.76,1.39);ox=e.clientX;oy=e.clientY;draw()}};
stage.onpointerup=stage.onpointercancel=()=>drag=false;
new ResizeObserver(layout).observe(stage);
new IntersectionObserver(e=>{active=e[0].isIntersecting;animate()}).observe(stage);
layout();change(location.hash==='#night');
