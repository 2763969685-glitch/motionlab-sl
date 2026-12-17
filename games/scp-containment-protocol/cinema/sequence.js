// Deterministic 3-D scene. Times in seconds. Matrices and particle tracks are
// evaluated directly from the clock, so a frame can be rendered independently.
async function setupFilm(w,h,plates){
 const T=window.THREE, scene=new T.Scene(), camera=new T.PerspectiveCamera(46,w/h,.04,180);
 const renderer=new T.WebGLRenderer({antialias:true,preserveDrawingBuffer:true,alpha:false});
 renderer.setSize(w,h);
 const PI=Math.PI,tau=2*PI,clamp=v=>Math.min(1,Math.max(0,v)),smooth=(a,b,t)=>{let v=clamp((t-a)/(b-a));return v*v*(3-2*v)};
 let seed=13648;
 const rand=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);
 const cv=(x,y=x)=>{let c=document.createElement('canvas');c.width=x;c.height=y;return c.getContext('2d')};
 const out=cv(w,h); document.body.appendChild(out.canvas);
 const photo=async src=>{let i=new Image;i.src=src;await i.decode();return i};
 const [door,eye]=await Promise.all(plates.map(photo));
 await Promise.all([document.fonts.load('900 125px Song','收容协议'),document.fonts.load('700 42px Display'), document.fonts.load('500 18px Mono')]);
 const texture=(ctx)=>{const t=new T.CanvasTexture(ctx.canvas);t.colorSpace=T.SRGBColorSpace;t.anisotropy=8;return t};
 const circle=(g,r,fill,width=1)=>{g.beginPath();g.arc(0,0,r,0,tau);if(fill){g.fillStyle=fill;g.fill()}else{g.lineWidth=width;g.stroke()}};
 const mat=(color,params={})=>new T.MeshStandardMaterial({color,...params});
 const lit=(color,params={})=>new T.MeshBasicMaterial({color,...params});
 const group=(parent=scene)=>{let g=new T.Group();parent.add(g);return g};
 const mesh=(geo,m,o=scene,x=0,y=0,z=0)=>{let a=new T.Mesh(geo,m);o.add(a);a.position.set(x,y,z);return a};
 const unit=new T.BoxGeometry(1,1,1),sq=new T.PlaneGeometry(1,1);
 function box(o,x,y,z,w,h,d,m){let a=mesh(unit,m,o,x,y,z);a.scale.set(w,h,d);return a}
 function card(o,x,y,z,w,h,m){let a=mesh(sq,m,o,x,y,z);a.scale.set(w,h,1);return a}
 // Textured steel leaves, including a split, weathered Foundation insignia.
 const skin=cv(3072,1728);skin.drawImage(door,0,0,3072,1728);
 const seal=await photo('data:image/svg+xml;charset=utf-8,'+encodeURIComponent(window.sealSVG));
 skin.globalAlpha=.82;skin.drawImage(seal,1281,482,510,510);
 skin.fillStyle='#f3f0dc';skin.textAlign='center';skin.font='700 96px Display';skin.letterSpacing='11px';
 skin.fillText('SCP FOUNDATION',1541,1094);
 skin.font='500 25px Mono';skin.letterSpacing='8px';skin.fillText('SECURE   /   CONTAIN   /   PROTECT',1540,1162);
 skin.globalAlpha=.6;skin.drawImage(door,door.width*.496,0,door.width*.008,door.height,1524,0,24,1728);
 skin.fillStyle='#1d1b18';for(let i=0;i<20000;i++){skin.globalAlpha=rand()*.63;skin.fillRect(1100+rand()*880,460+rand()*730,rand()*4,rand()*4)}
 const black=mat(0x121419,{roughness:.46,metalness:.5}), silver=mat(0x909398,{metalness:.52,roughness:.26});
 const red=lit(0xfe2315), white=lit(0xeeeef5);
 const doors=[-1,1].map(s=>{
   const a=group(),face=cv(1536,1728);face.drawImage(skin.canvas,s<0?0:-1536,0);
   const plate=mat(0xdddddd,{map:texture(face),roughness:.77,metalness:.08});
   box(a,s*1.92,0,-.29,3.84,4.32,.56,black);
   card(a,s*1.92,0,0,3.84,4.32,plate);
   box(a,s*.03,0,-.05,.044,4.32,.06,silver);
   for(let j=-3;j<=3;j++){box(a,s*.02,j*.596,-.25,.076,.43,.38,black);box(a,s*.005,j*.596,-.21,.08,.34,.021,red)}
   return a;
 });
 const amb=new T.HemisphereLight(0xf7faff,0x90929a,1.2);scene.add(amb);
 const light=(color,power,x,y,z,r)=>{let a=new T.PointLight(color,power,r);scene.add(a);a.position.set(x,y,z);return a};
 const lock=light(0xff1706,1,0,1.4,14,5), lamp=light(0xf3f6ff,10,-.52,2.95,16.2,8);
 const main=light(0xfffaff,64,-3,4.1,2,25),rim=light(0xeaf4ff,78,4,-1,-2,22);
 const back=light(0xffffff,72,0,.4,-4,32);
 // Overexposed, foggy vanishing point and receding blocks.
 scene.fog=new T.FogExp2(0x89909a,.035);
 let bg=cv(1536,1024),grad=bg.createRadialGradient(768,512,8,768,512,695);
 grad.addColorStop(0,'#fefeff');grad.addColorStop(.37,'#cacdd2');grad.addColorStop(.68,'#393c40');grad.addColorStop(1,'#050608');
 bg.fillStyle=grad;bg.fillRect(0,0,1536,1024);bg.fillStyle='#ffffff62';bg.fillRect(0,508,1536,8);
 card(scene,0,0,-52,105,70,lit(0xffffff,{map:texture(bg),fog:false}));
 const tower=cv(512);
 let g=tower.createLinearGradient(0,0,290,512);g.addColorStop(0,'#17181b');g.addColorStop(.62,'#43454a');g.addColorStop(1,'#08090b');tower.fillStyle=g;tower.fillRect(0,0,512,512);
 tower.strokeStyle='#8c8d90';tower.lineWidth=2;tower.strokeRect(0,0,512,512);
 for(let i=0;i<4;i++) for(let j=0;j<4;j++){tower.strokeStyle='#111';tower.strokeRect(i*128+1,j*128+1,126,126);tower.strokeStyle='#797b80';tower.strokeRect(i*128+3,j*128+3,122,122);for(let q=0;q<9;q++){tower.fillStyle=rand()<.15?'#dddfe2':'#5a5b5c';tower.fillRect(i*128+rand()*116+6,j*128+rand()*116+6,3,3)}}
 const pillar=mat(0x898989,{map:texture(tower),roughness:.32,metalness:.38});
 const city=group();
 for(let s of [-1,1])for(let j=0;j<160;j++){
  let z=rand()*59-49, d=1.2+rand()*4,y=1.15+rand()*6;
  let a=box(city,s*(d*.5+3.9+rand()*7.7),(rand()>.5?1:-1)*y,z,d,d,d,pillar);
  if(j%4===0){a.position.y*=.1;a.rotation.y=rand()*.36}
  if(j%8===0)box(city,a.position.x-s*d*.5,a.position.y,z,.025,.032,d,white);
 }
 for(let s of [-1,1])for(let j=0;j<100;j++){
  const size=.64+rand()*3.9;
  box(city,(rand()-.5)*14,s*(size*.5+2.95+rand()*5),rand()*56-47,size,size,size,pillar);
 }
 const motes=[],shine=lit(0xeeeeff);
 for(let j=0;j<190;j++){
   let a=rand()*tau,r=2.4+rand()*11,d=.016+Math.pow(rand(),3)*.38;
   let m=box(city,r*Math.cos(a),r*Math.sin(a),rand()*35-21,d,d,d,j%7===0?shine:black);
   motes.push({m,seed:rand()*tau,y:m.position.y});
 }
 const pts=new T.BufferGeometry(),vs=[];
 for(let i=0;i<5400;i++)vs.push((rand()-.5)*31,(rand()-.5)*22,rand()*45-29);
 pts.setAttribute('position',new T.Float32BufferAttribute(vs,3));
 const dust=new T.Points(pts,new T.PointsMaterial({color:0xffffff,size:.018,transparent:true,opacity:.84}));scene.add(dust);
 // Bevelled tiles and machine-cut face plates.
 const brass=cv(512),base=brass.createLinearGradient(40,0,420,512);
 ['#999ca1','#2a2a2d','#0e0e11','#3c3c43','#17171c','#060809'].forEach((v,i)=>base.addColorStop(i/5,v));
 brass.fillStyle=base;brass.fillRect(0,0,512,512);
 for(let j=0;j<9000;j++){brass.fillStyle='rgba(220,219,220,'+rand()*.26+')';brass.fillRect(rand()*512,rand()*512,rand()*6,1)}
 brass.strokeStyle='#d0d1d2';brass.lineWidth=3;brass.strokeRect(7,7,498,498);
 brass.strokeStyle='#161719';brass.lineWidth=6;brass.strokeRect(16,16,480,480);
 brass.strokeStyle='#8e8f90';brass.lineWidth=1;brass.strokeRect(23,23,466,466);
 for(let i=0;i<4;i++){brass.translate(256,256);brass.rotate(PI/2);brass.translate(-256,-256);brass.fillStyle='#b5b7b7';brass.fillRect(42,42,6,6);brass.fillRect(228,23,56,3)}
 const tile=mat(0xbbbdc1,{map:texture(brass),roughness:.29,metalness:.36});
 const iris=cv(1024);iris.drawImage(brass.canvas,0,0,1024,1024);iris.translate(512,512);
 iris.strokeStyle='#fff';circle(iris,394,'#08090a');circle(iris,394,null,6);circle(iris,376,null,1);
 const sm=iris.createRadialGradient(0,0,99,0,0,320);sm.addColorStop(0,'#2e0e10');sm.addColorStop(.32,'#807a73');sm.addColorStop(.85,'#373634');sm.addColorStop(1,'#090909');circle(iris,326,sm);
 for(let j=0;j<3400;j++){
  iris.rotate(tau/3400);iris.strokeStyle=rand()>.38?'#bbb7b2':'#000';iris.globalAlpha=rand()*.68;iris.lineWidth=rand()*3;iris.beginPath();iris.moveTo(100+rand()*88,0);iris.quadraticCurveTo(190,rand()*42-26,240+rand()*81,rand()*34-20);iris.stroke();
 }
 iris.globalAlpha=1;iris.strokeStyle='#ddd';for(let j=0;j<180;j++){iris.rotate(tau/180);iris.fillStyle='#ccc';iris.fillRect(343,0,j%5?9:23,j%5?1.5:4)}
 circle(iris,137,'#95140f');circle(iris,130,'#08080a');
 iris.drawImage(seal,-83,-83,166,166);
 const target=lit(0xffffff,{map:texture(iris)});
 const root=group(),pieces=[];
 const bevel=new T.BoxGeometry(.913,.913,.913),edgeGeo=new T.EdgesGeometry(bevel),edgeMat=new T.LineBasicMaterial({color:0xb9bec5});
 for(let x=-1;x<=1;x++)for(let y=-1;y<=1;y++)for(let z=-1;z<=1;z++){
  let part=group(root);
  mesh(bevel,tile,part);part.add(new T.LineSegments(edgeGeo,edgeMat));
  if((x===0&&y===0&&z===1)||(y===0&&z===0&&x===-1)){
    const fac=card(part,0,0,.457,.91,.91,target);
    if(!z){fac.rotation.y=-PI*.5;fac.position.set(-.457,0,0)}
  }
  pieces.push({part,x,y,z,p:rand()*.8});
 }
 const frames=[];
 for(let k=0;k<5;k++){
  let f=group(); f.position.z=-1.5-k*2.1;
  let d=4.65+k*.95;
  for(let j=0;j<4;j++){
    let rail=group(f);rail.rotation.z=j*PI*.5;
    box(rail,0,d*.5,0,d+.08,.128,.14,silver);box(rail,0,d*.5+.028,.078,d,.04,.03,black);
    box(rail,0,d*.5-.05,.08,d,.018,.02,k===1?red:white);
    box(rail,-d*.5,d*.5,0,.23,.23,.23,black);
  }
  frames.push(f);
 }
 const vignette=out.createRadialGradient(w/2,h*.49,h*.19,w/2,h*.49,w*.59);
 vignette.addColorStop(0,'rgba(0,0,0,0)');vignette.addColorStop(.72,'rgba(0,0,0,.34)');vignette.addColorStop(1,'#000b');
 const write=(c,x,y,text,font,spacing,color)=>{c.fillStyle=color;c.textAlign='center';c.font=font;c.letterSpacing=spacing+'px';c.fillText(text,x+spacing/2,y)};
 return function draw(t){
  const open=smooth(1.42,3.98,t),zoom=smooth(1.45,5.84,t),drop=smooth(5.25,7.56,t),flat=smooth(4.1,6.92,t);
  camera.position.set(.25*Math.sin(zoom*PI),-.23*Math.sin(zoom*PI),18.6-.44*smooth(0,1.6,t)-11.08*zoom-5.68*Math.pow(drop,2));
  camera.lookAt(0,0,0);camera.rotateZ(Math.sin(zoom*PI)*.2-.065*Math.sin(flat*PI));
  for(let j=0;j<2;j++){
   doors[j].position.set((j?1:-1)*(.044*smooth(1.22,1.45,t)+open*4.85),0,13.55-.14*smooth(1,1.31,t));
   doors[j].visible=t<3.97;
  }
  lamp.intensity=8+smooth(0,1,t)*3;lock.intensity=(.55+.37*Math.sin(t*10))*(1-open)*4;
  city.rotation.z=.15*Math.sin(t*.78);
  motes.forEach(({m,seed,y})=>{m.rotation.set(seed+t*.31,t*.55+seed,seed-t*.62);m.position.y=y+Math.sin(t+seed)*.66});
  dust.rotation.z=t*.042;
  root.rotation.set((1-flat)*(.42+.13*Math.sin(t*1.26)),(1-flat)*(1.6-(t-2.5)*.46),(.19*Math.cos(t*1.35))*(1-flat));
  const burst=smooth(5.35,7.32,t);
  for(let {part,x,y,z,p} of pieces){
   let move=(x||y)?burst:0;
   const d=.953+.042*Math.sin(t*3)+move*(2+p*4.1);
   part.position.set(x*d,y*d,z*.958+move*(p-.2)*5);
   part.rotation.set(move*x*1.4,move*p*4,move*y*p*2.9);
  }
  frames.forEach((f,i)=>f.rotation.z=PI/4+.06*i+(t-4)*(.125+i*.035)*(i%2?1:-1)+drop*.76);
  out.globalAlpha=1;out.fillStyle='#070707';out.fillRect(0,0,w,h);
  if(t<7.44){
   renderer.render(scene,camera);
   out.globalAlpha=.64+.36*smooth(0,.43,t);out.drawImage(renderer.domElement,0,0);
   out.globalAlpha=1;out.fillStyle=vignette;out.fillRect(0,0,w,h);
  }
  if(t>=7.37)out.drawImage(eye,0,0,w,h);
  const flare=smooth(7.09,7.375,t)*(1-smooth(7.39,7.91,t));
  out.fillStyle='rgba(248,245,242,'+flare+')';out.fillRect(0,0,w,h);
  if(t>=7.37){
    out.save();out.scale(w/1920,h/1080);
    out.globalAlpha=smooth(7.68,8.68,t);
    out.shadowColor='#000';out.shadowBlur=16;
    write(out,960,860,'收容协议','900 124px Song',24,'#f3f2eb');
    write(out,960,922,'SCP   /   CONTAINMENT PROTOCOL','500 23px Mono',8,'#efefe9');
    out.restore();
  }
  return out.canvas;
 };
}
