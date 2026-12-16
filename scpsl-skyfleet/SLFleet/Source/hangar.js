import * as T from 'three';
import {OrbitControls} from 'three/examples/jsm/controls/OrbitControls.js';
import {RoomEnvironment} from 'three/examples/jsm/environments/RoomEnvironment.js';
const $=s=>document.querySelector(s),all=s=>Array.from(document.querySelectorAll(s));
const list=JSON.parse($('#data').textContent);
const stage=$('#stage'),img=$('#picture'),note=$('#note');
const geo={0:new T.SphereGeometry(.5,24,17),2:new T.CylinderGeometry(.5,.5,2,20),3:new T.BoxGeometry()};
const materials=new Map();
let scene,renderer,camera,controls,group,pick=4,mode='hero',view3=false;
function resized(){
    if(!renderer||!group)return;
    const w=stage.clientWidth,h=stage.clientHeight,k=w/h;
    const a=1.16*Math.max(group.userData.halfW,group.userData.halfH*k);
    camera.left=-a;
    camera.right=-camera.left;
    camera.top=a/k;
    camera.bottom=-camera.top;
    camera.updateProjectionMatrix();
    renderer.setSize(w,h,false);
    draw();
}
function draw(){if(renderer&&view3)renderer.render(scene,camera)}
function init(){
    renderer=new T.WebGLRenderer({alpha:true,antialias:true});
    renderer.setPixelRatio(Math.min(devicePixelRatio,2));
    stage.appendChild(renderer.domElement);
    scene=new T.Scene();
    scene.background=null;
    camera=new T.OrthographicCamera(-10,10,10,-10,.1,130);
    controls=new OrbitControls(camera,renderer.domElement);
    controls.enablePan=false;controls.minZoom=.6;controls.maxZoom=5;
    controls.addEventListener('change',draw);
    const env=new T.PMREMGenerator(renderer);
    const room=new RoomEnvironment();
    scene.environment=env.fromScene(room,.04).texture;scene.environmentIntensity=.72;
    room.dispose();env.dispose();
    const addLight=(x,y,z,c,strength)=>{
        const l=new T.DirectionalLight(c,strength);l.position.set(x,y,z);scene.add(l)
    };
    addLight(-4,9,5,0xfff4e6,2.05);addLight(2,1,-5,0x87ceff,2.45);
    addLight(5,4,3,0xc6deff,.87);
    scene.add(new T.HemisphereLight(0xe2efff,0x546e91,.61));
    new ResizeObserver(resized).observe(stage)
}
function mesh(data){
    if(group)scene.remove(group);
    group=new T.Group();
    for(const [type,hex,x,y,z,rx,ry,rz,sx,sy,sz] of data){
        if(!materials.has(hex)) {
            const glow=hex==='#f3fbff'||hex==='#5cf3ff';
            materials.set(hex,new T.MeshStandardMaterial({color:hex,roughness:.37,metalness:.25,emissive:glow?hex:0,emissiveIntensity:.5}))
        }
        const ob=new T.Mesh(geo[type],materials.get(hex)),d=Math.PI/180;
        ob.position.set(x,y,-z);
        ob.rotation.set(-rx*d,-ry*d,rz*d,'YXZ');
        ob.scale.set(sx,sy,sz);group.add(ob)
    }
    const bounds=new T.Box3().setFromObject(group,true);
    group.position.copy(bounds.getCenter(new T.Vector3())).multiplyScalar(-1);
    scene.add(group);camera.position.set(19,18,17);camera.zoom=1;
    controls.target.set(0,0,0);controls.update();
    group.updateMatrixWorld(true);camera.updateMatrixWorld(true);
    let halfW=0,halfH=0;
    const p=new T.Vector3(),mv=new T.Matrix4();
    for(const part of group.children){
        mv.multiplyMatrices(camera.matrixWorldInverse,part.matrixWorld);
        const vertices=part.geometry.attributes.position;
        for(let i=0;i<vertices.count;i++){
            p.fromBufferAttribute(vertices,i).applyMatrix4(mv);
            halfW=Math.max(halfW,Math.abs(p.x));halfH=Math.max(halfH,Math.abs(p.y));
        }
    }
    Object.assign(group.userData,{halfW,halfH});resized()
}
function show(){
    const d=list[pick],lite=mode==='lite';
    let error=false;
    img.src=d.frames[mode];img.alt=d.name;
    if(view3){
        try{if(!renderer)init();mesh(lite?d.lite:d.show)}
        catch(e){view3=false;error=true;console.error(e)}
    }
    img.hidden=view3;
    if(renderer)renderer.domElement.hidden=!view3;
    $('#name').textContent=d.team+'　'+d.id+' '+d.name;
    $('#count').textContent=d.role+'型　·　'+(lite?d.lite.length:d.show.length)+' 个基础体　·　'+(lite?d.lowFaces:d.faces).toLocaleString('zh-CN')+' 三角面';
    note.textContent=error?'浏览器未启用 WebGL，可切换下方机型查看渲染图。':view3?'拖动旋转，滚轮缩放。再次点「旋转」复位。':'SL 原生模型离线渲染，游戏内光照会有差异。';
    for(const el of all('[data-id]'))el.setAttribute('aria-pressed',Number(el.dataset.id)===pick);
    for(const el of all('[data-view]'))el.setAttribute('aria-pressed',el.dataset.view===mode&&!view3);
    $('#spin').setAttribute('aria-pressed',view3);
    $('#spin').textContent=(lite?'精简版':'展示版')+' · 旋转';
}
for(const el of all('[data-id]'))el.onclick=()=>{pick=Number(el.dataset.id);show()};
for(const el of all('[data-view]'))el.onclick=()=>{view3=false;mode=el.dataset.view;show()};
$('#spin').onclick=()=>{view3=true;show()};
show();
