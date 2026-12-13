(() => {
'use strict';
const E = OrbitalEngine, V = E.Vector3, $ = selector => document.querySelector(selector);
const stage = $('#stage'), canvas = $('#view'), status = $('#status');
const spin = $('#spin'), reset = $('#reset'), full = $('#full');
const views = [...document.querySelectorAll('[data-shot]')];
const models = [...document.querySelectorAll('[data-model]')];
const hasFerry = $('#ferry-data').hasChildNodes();
const profiles = {
  station: {
    name:'ORBITAL-07', title:'轮回轨道投放站', label:'轨道站', shots:['全景','机环','投放舱','背面'],
    data:'#data', parts:'#primitive-table', action:'离轨分离', roll:-1.08,
  },
  ferry: {
    name:'FERRY-02', title:'「摆渡号」轨道运输舰', label:'摆渡号', shots:['全景','舰桥','投放舱','舰尾'],
    data:'#ferry-data', parts:'#ferry-table', action:'舱底投放', roll:-1.18,
  },
};
const play = $('#play'), range = $('#timeline'), current = $('#current');
const motionOK = !matchMedia('(prefers-reduced-motion: reduce)').matches;
function error(reason) {
  status.classList.add('error');
  status.hidden = false;
  status.textContent = reason;
}

// Keep the GLB inside the file so both geometry and materials work via file://.
async function readGLB(selector) {
  const data = $(selector);
  const encoded = data.textContent;
  const blocks = [];
  for (let start=0; start<encoded.length; start+=262144) {
    const piece = encoded.slice(start,start+262144);
    if (Uint8Array.fromBase64) blocks.push(Uint8Array.fromBase64(piece));
    else {
      const raw = atob(piece), bytes = new Uint8Array(raw.length);
      for (let n=0; n<raw.length; n++) bytes[n] = raw.charCodeAt(n);
      blocks.push(bytes);
    }
  }
  const stream = new Blob(blocks).stream().pipeThrough(new DecompressionStream('gzip'));
  const bytes = await new Response(stream).arrayBuffer();
  const loader = new E.GLTFLoader();
  const result = await loader.parseAsync(bytes, '');
  data.remove();
  return result;
}

// Each table uses the same local basis as its model. Unlike Unity, our cylinder has unit height.
const geometry = {
  Cube: new E.BoxGeometry(1,1,1),
  Sphere: new E.SphereGeometry(.5,24,16),
  Cylinder: new E.CylinderGeometry(.5,.5,1,20),
};
const finish = new E.MeshStandardMaterial({metalness:.12,roughness:.45});
function buildPrimitives(selector) {
  const data = JSON.parse($(selector).textContent);
  const simple = new E.Group(), pod = new E.Group();
  simple.add(pod);
  const bins = new Map();
  for (const part of data) {
    const key = part[0]+'-'+part[1];
    if (!bins.has(key)) bins.set(key, []);
    bins.get(key).push(part);
  }
  for (const parts of bins.values()) {
    const [group,shape] = parts[0];
    const batch = new E.InstancedMesh(geometry[shape], finish, parts.length);
    batch.castShadow = batch.receiveShadow = true;
    parts.forEach((part,i) => {
      const [,,rgb,x,y,z,sx,sy,sz,qx,qy,qz,qw] = part;
      const q = new E.Quaternion(qx,qy,qz,qw).normalize();
      batch.setMatrixAt(i, new E.Matrix4().compose(new V(x,y,z),q,new V(sx,sy,sz)));
      batch.setColorAt(i,new E.Color(rgb));
    });
    (group==='pod' ? pod : simple).add(batch);
  }
  simple.visible=false;
  return {simple,pod,count:data.length};
}

async function run() {
  if (!globalThis.DecompressionStream) return error('请使用支持 Gzip 解压的新版 Chrome、Edge、Firefox 或 Safari 打开。');
  const gl = canvas.getContext('webgl2', {alpha:true, antialias:true, powerPreference:'high-performance'});
  if (!gl) return error('此窗口无法启动 WebGL 2。请用开启硬件加速的浏览器打开本地 HTML。');
  canvas.addEventListener('webglcontextlost', ev => {
    ev.preventDefault();
    error('图形设备连接已中断，恢复后将重新装入模型。');
  });
  canvas.addEventListener('webglcontextrestored', () => location.reload());

  const renderer = new E.WebGLRenderer({canvas, context:gl, alpha:true, antialias:true});
  renderer.outputColorSpace = E.SRGBColorSpace;
  renderer.toneMapping = E.ACESFilmicToneMapping;
  renderer.toneMappingExposure = .95;
  renderer.setClearColor(0,0);
  const scene = new E.Scene(), camera = new E.PerspectiveCamera(28,1,.065,650);
  const orbit = new E.OrbitControls(camera,canvas);
  orbit.minDistance = 1.2;
  orbit.maxDistance = 390;
  orbit.rotateSpeed = .65;
  orbit.zoomSpeed = .8;
  orbit.panSpeed = .92;
  orbit.autoRotateSpeed = .96;
  const room = new E.RoomEnvironment();
  const env = new E.PMREMGenerator(renderer);
  scene.environment = env.fromScene(room,.03).texture;
  scene.environmentIntensity = .37;
  room.dispose();
  env.dispose();

  const key = new E.DirectionalLight(0xfff2de,2.82);
  key.position.set(-29,36,17);
  const portable = matchMedia('(pointer:coarse)').matches;
  // Cache a single directional depth pass when only the observer moves.
  renderer.shadowMap.enabled = !portable;
  renderer.shadowMap.type = E.PCFSoftShadowMap;
  renderer.shadowMap.autoUpdate = false;
  key.castShadow = true;
  key.shadow.mapSize.set(2048,2048);
  Object.assign(key.shadow.camera,{near:2,far:90,left:-38,right:38,bottom:-33,top:33});
  key.shadow.camera.updateProjectionMatrix();
  key.shadow.bias = -.00012;
  key.shadow.normalBias = .028;
  const rim = new E.DirectionalLight(0xa2ccff,2.74);
  rim.position.set(9,19,-16);
  const fill = new E.DirectionalLight(0x80baff,.45);
  fill.position.set(18,-8,12);
  const bounce = new E.HemisphereLight(0xe6f5ff,0x677ea4,.28);
  scene.add(key,rim,fill,bounce);
  const platform = new E.Group();
  scene.add(platform);
  const cache = new Map();
  let active, profile, model, sl, bounds, pod, mixer, actions, duration, startTime, podHome;
  let loading = false;
  async function loadModel(id) {
    if (cache.has(id)) return cache.get(id);
    const spec = profiles[id];
    const glb = await readGLB(spec.data);
    const model = glb.scene, sl = buildPrimitives(spec.parts);
    const bounds = [];
    let pod;
    function includeMesh(node) {
      if (!node.isMesh) return;
      const geo = node.geometry;
      if (!geo.boundingBox) geo.computeBoundingBox();
      const box = geo.boundingBox;
      for (let i=0; i<8; i++) bounds.push(new V(
        (i&1 ? box.max : box.min).x, (i&2 ? box.max : box.min).y, (i&4 ? box.max : box.min).z
      ).applyMatrix4(node.matrixWorld));
    }
    model.updateMatrixWorld(true);
    model.traverse(node => {
      if (/^POD[-_. ]?01$/i.test(node.name)) pod = node;
      if (!node.isMesh) return;
      node.castShadow = node.receiveShadow = true;
      includeMesh(node);
      for (const mat of [].concat(node.material)) {
        if (mat.map) mat.map.anisotropy = Math.min(8,renderer.capabilities.getMaxAnisotropy());
      }
    });
    if (!pod) pod = model.getObjectByName('POD-01');
    const mixer = new E.AnimationMixer(model), actions = [];
    let duration = 0;
    // Some glTF exporters retain the frame-1 time offset. Keep all channels aligned.
    const starts = glb.animations.flatMap(c => c.tracks.map(t => t.times[0]));
    const startTime = starts.length ? Math.min(...starts) : 0;
    for (const clip of glb.animations) {
      const action = mixer.clipAction(clip);
      action.setLoop(E.LoopOnce,1);
      action.clampWhenFinished = true;
      action.play();
      action.paused = true;
      actions.push(action);
      duration = Math.max(duration,clip.duration - startTime);
    }
    const podHome = pod ? pod.getWorldPosition(new V()) : new V();
    // Both clips pause with the pod fully extended at 4.5 s. Include this
    // second extent so an ultrawide overview retains the entire travel path.
    if (pod && duration>=4.5) {
      for (const a of actions) a.time = Math.min(4.5+startTime,a.getClip().duration);
      mixer.update(0);
      model.updateMatrixWorld(true);
      pod.traverse(includeMesh);
    }
    const entry = {model,sl,bounds,pod,mixer,actions,duration,startTime,podHome};
    cache.set(id,entry);
    return entry;
  }

  // A dim shell around the camera gives stars angular parallax without an external map.
  let seed = 7001;
  function random() { seed = Math.imul(seed,1664525)+1013904223 >>> 0; return seed / 4294967296; }
  const points = [], colors = [];
  for (let i=0; i<3400; i++) {
    const z = random()*2-1, a = random()*2*Math.PI, r = Math.sqrt(1-z*z);
    points.push(490*r*Math.cos(a),490*r*Math.sin(a),490*z);
    const v = .09+.55*random()**5;
    colors.push(v*.72,v*.9,v);
  }
  const sky = new E.BufferGeometry();
  sky.setAttribute('position', new E.Float32BufferAttribute(points,3));
  sky.setAttribute('color', new E.Float32BufferAttribute(colors,3));
  const stars = new E.Points(sky,new E.PointsMaterial({size:1.08,sizeAttenuation:false,
    vertexColors:true,depthWrite:false,transparent:true,opacity:.48,blending:E.AdditiveBlending,toneMapped:false}));
  stars.frustumCulled = false;
  scene.add(stars);
  // Convert the descendant's world pose back to the shared rig, including portrait roll.
  const rootPosition = () => pod ? pod.getWorldPosition(new V()) : new V();
  const podDelta = () => platform.worldToLocal(rootPosition()).sub(podHome);
  let selected = 0, moving = null, time = 0, playing = false, playEpoch = 0;
  let lastFrame = 0, queued = 0, dragging = false, size = [0,0];
  function request() {
    if (!queued && !document.hidden) queued = requestAnimationFrame(draw);
  }

  // Find the closest perspective fit for the actual model, allowing asymmetric wing depth.
  function fit(direction) {
    const depth = direction.clone().normalize();
    const right = new V().crossVectors(camera.up,depth).normalize();
    const up = new V().crossVectors(depth,right);
    const yFov = Math.tan(E.MathUtils.degToRad(camera.fov/2))*.9;
    const xFov = yFov*camera.aspect;
    let east=-Infinity, west=-Infinity, north=-Infinity, south=-Infinity;
    for (const source of bounds) {
      const p = source.clone().applyQuaternion(platform.quaternion);
      const x = p.dot(right), y = p.dot(up), z = p.dot(depth);
      east = Math.max(east, z+x/xFov);
      west = Math.max(west, z-x/xFov);
      north = Math.max(north, z+y/yFov);
      south = Math.max(south, z-y/yFov);
    }
    const distance = Math.max(east+west,north+south)/2;
    const target = right.multiplyScalar((east-west)*xFov/2).addScaledVector(up,(north-south)*yFov/2);
    return {target,offset:depth.multiplyScalar(distance)};
  }
  function pose(index) {
    const ferry = active==='ferry', q = platform.quaternion;
    if (index===0) return fit((ferry ? new V(-.59,.32,1) : new V(.60,.53,1)).applyQuaternion(q));
    if (!ferry && index===3) return fit(new V(-.54,-.37,-1).applyQuaternion(q));
    let target,direction,span;
    if (ferry && index===1) {
      target=new V(8,3.7,0); direction=new V(-.72,.34,1); span=13.6;
    } else if (ferry && index===3) {
      target=new V(18.7,0,0); direction=new V(1,.32,.64); span=18.4;
    } else if (index===2) {
      target=podHome.clone().add(podDelta());
      if (!ferry) target.add(new V(0,.05,2.8));
      direction=ferry ? new V(-.82,-.53,1) : new V(.88,.34,1);
      span=ferry ? 8.9 : 7.7;
    } else {
      target=new V(0,0,.7); direction=new V(-.39,.19,1); span=24.8;
    }
    const distance = (span/2) / (Math.tan(E.MathUtils.degToRad(camera.fov/2))*Math.min(1,camera.aspect));
    return {target:target.applyQuaternion(q),offset:direction.setLength(distance).applyQuaternion(q)};
  }
  function spinning(on) {
    orbit.autoRotate = on;
    spin.setAttribute('aria-pressed',String(on));
    if (on && !dragging && (selected===0 || (active==='station' && selected===3))) {
      // Fit the full azimuth sweep before turning so that the near wing stays in frame.
      const direction = camera.position.clone().sub(orbit.target).normalize();
      const ySlope = Math.tan(E.MathUtils.degToRad(camera.fov/2))*.92;
      const xSlope = ySlope*camera.aspect;
      const c = direction.y, s = Math.hypot(direction.x,direction.z);
      let d = 0;
      for (const point of bounds) {
        const p = point.clone().applyQuaternion(platform.quaternion);
        const r = Math.hypot(p.x,p.z);
        d = Math.max(d, r*Math.hypot(s,1/xSlope)+p.y*c,
          r*Math.abs(s-c/ySlope)+p.y*(c+s/ySlope),
          r*Math.abs(s+c/ySlope)+p.y*(c-s/ySlope));
      }
      flyTo({target:new V(),offset:direction.setLength(Math.min(d,orbit.maxDistance))});
    }
    request();
  }
  function startShot(index, instant=false) {
    selected = index;
    views.forEach((v,n) => v.setAttribute('aria-pressed', String(n===index)));
    flyTo(pose(index),instant);
  }
  function flyTo(next,instant=false) {
    if (instant || !motionOK) {
      moving = null;
      orbit.target.copy(next.target);
      camera.position.copy(next.target).add(next.offset);
      orbit.update(0);
    } else {
      const a = new E.Spherical().setFromVector3(camera.position.clone().sub(orbit.target));
      const b = new E.Spherical().setFromVector3(next.offset);
      b.theta = a.theta + Math.atan2(Math.sin(b.theta-a.theta),Math.cos(b.theta-a.theta));
      moving = {a,b,from:orbit.target.clone(),to:next.target,epoch:performance.now()};
    }
    request();
  }
  function seek(value) {
    const before = rootPosition();
    time = Math.max(0,Math.min(duration,value));
    // Assign paused actions directly to permit exact, bidirectional seeking at both endpoints.
    for (const a of actions) a.time = Math.min(time+startTime,a.getClip().duration);
    mixer.update(0);
    renderer.shadowMap.needsUpdate = renderer.shadowMap.enabled;
    sl.pod.position.copy(podDelta());
    if (selected===2) {
      const delta = rootPosition().sub(before);
      if (moving) moving.to.add(delta);
      else { orbit.target.add(delta); camera.position.add(delta); }
    }
    current.textContent = time.toFixed(2);
    range.value = time;
    range.style.setProperty('--position', (time / (duration || 1) * 100)+'%');
    range.setAttribute('aria-valuetext', time.toFixed(2)+' 秒');
  }
  function playback(on) {
    playing = on && duration>0;
    if (playing && time>=duration-.0001) seek(0);
    playEpoch = performance.now()-time*1000;
    play.dataset.on = playing;
    play.setAttribute('aria-label', playing?'暂停':'播放');
    request();
  }
  function draw(now) {
    queued=0;
    if (!active) return;
    const dt = lastFrame>0 ? E.MathUtils.clamp((now-lastFrame)/1000,0,.08) : 0;
    lastFrame=now;
    if (playing) {
      seek((now-playEpoch)/1000);
      if (time>=duration) playback(false);
    }
    if (moving) {
      const {a,b,from,to,epoch} = moving;
      const u = E.MathUtils.clamp((now-epoch)/740,0,1);
      const f = u*u*u*(u*(6*u-15)+10);
      const radius = a.radius*(b.radius/a.radius)**f;
      orbit.target.lerpVectors(from,to,f);
      camera.position.setFromSphericalCoords(radius,a.phi+(b.phi-a.phi)*f,a.theta+(b.theta-a.theta)*f).add(orbit.target);
      if (u>=1) moving=null;
    }
    orbit.update(moving ? 0 : dt);
    stars.position.copy(camera.position);
    renderer.render(scene,camera);
    if (playing || moving || orbit.autoRotate) request();
  }
  function resize() {
    const width = stage.clientWidth, height = stage.clientHeight;
    const safe = stage.getBoundingClientRect(), fullHeight = document.documentElement.clientHeight;
    if (!width || !height || (size[0]===width && size[1]===height && size[2]===fullHeight)) return;
    const first = !size[0];
    size = [width,height,fullHeight];
    // Continue close-up geometry under the controls, preserving the clear central framing.
    canvas.style.height=fullHeight+'px';
    canvas.style.top=(-safe.top)+'px';
    canvas.style.setProperty('--top-fade',safe.top*.79+'px');
    canvas.style.setProperty('--top-safe',(safe.top+Math.min(height*.055,35))+'px');
    canvas.style.setProperty('--bottom-safe',(safe.bottom-Math.min(height*.055,35))+'px');
    canvas.style.setProperty('--bottom-fade',(safe.bottom+(fullHeight-safe.bottom)*.23)+'px');
    camera.setViewOffset(width,height,0,-safe.top,width,fullHeight);
    // Put the long axis closer to vertical in portrait.
    platform.rotation.z = profile.roll * (1 - E.MathUtils.smoothstep(camera.aspect,.66,active==='ferry'?1.52:1.23));
    renderer.shadowMap.needsUpdate = renderer.shadowMap.enabled;
    renderer.setPixelRatio(Math.min(Math.max(devicePixelRatio,portable?1:1.35),2,Math.sqrt(5e6/(width*fullHeight))));
    renderer.setSize(width,fullHeight,false);
    if (first || !dragging) {
      startShot(selected,true);
      if (orbit.autoRotate) spinning(true);
    }
    request();
  }
  const quality = $('#quality'), subtitle = $('.subtitle');
  function chooseModel(simple) {
    model.visible = !simple;
    sl.simple.visible = simple;
    $('#simple').setAttribute('aria-pressed', String(simple));
    $('#fine').setAttribute('aria-pressed', String(!simple));
    subtitle.classList.toggle('simple',simple);
    subtitle.textContent = simple ? 'SL 几何预览 · '+sl.count+' 件' : profile.title;
    renderer.shadowMap.needsUpdate = renderer.shadowMap.enabled;
    request();
  }
  $('#simple').onclick = () => chooseModel(true);
  $('#fine').onclick = () => chooseModel(false);
  function freeze(on) {
    loading = on;
    orbit.enabled = !on;
    document.querySelectorAll('button:not(#full),input').forEach(el => el.disabled=on);
  }
  async function switchModel(id) {
    if (loading || active===id) return;
    freeze(true);
    const simple = sl?.simple.visible, fraction = duration ? time/duration : 0;
    moving=null;
    if (active) { playback(false); spinning(false); }
    const label = '正在载入'+profiles[id].label;
    const timer = setTimeout(() => {
      status.textContent=label; status.className='pending'; status.hidden=false;
    },180);
    if (!active) status.textContent=label;
    try {
      const entry = await loadModel(id);
      active=id;
      profile=profiles[id];
      ({model,sl,bounds,pod,mixer,actions,duration,startTime,podHome}=entry);
      platform.clear();
      platform.add(model,sl.simple);
      selected=0; dragging=false;
      $('h1').textContent=profile.name;
      document.title=profile.name+' · '+profile.title;
      canvas.setAttribute('aria-label',profile.title+'。拖动旋转，滚轮或双指缩放，右键或双指平移。');
      $('#action').textContent=profile.action;
      views.forEach((v,i) => {
        v.textContent=profile.shots[i];
        v.title=(i===2 ? '跟随 POD-01' : profile.shots[i])+' ('+(i+1)+')';
      });
      models.forEach(el => el.setAttribute('aria-pressed',String(el.dataset.model===active)));
      quality.hidden=!sl.count;
      chooseModel(Boolean(simple && sl.count));
      $('.playbar').hidden=!duration;
      range.max=duration;
      $('#total').textContent=duration.toFixed(2);
      seek(fraction*duration);
      size=[0,0];
      resize();
      status.hidden=true;
      freeze(false);
    } finally {
      clearTimeout(timer);
    }
  }
  function picking(id) {
    switchModel(id).catch(err=>{
      console.error(err);
      freeze(false);
      error('模型未能载入。请确认 HTML 文件完整。');
      setTimeout(()=>{ if (active) status.hidden=true; },2500);
    });
  }
  if (hasFerry) {
    $('#models').hidden=false;
    $('header').classList.add('multi');
    models.forEach(el=>el.onclick=()=>picking(el.dataset.model));
    addEventListener('hashchange',()=>picking(location.hash==='#ferry'?'ferry':'station'));
  }
  orbit.addEventListener('start', () => {
    moving=null;
    dragging=true;
    spinning(false);
  });
  orbit.addEventListener('change',request);
  play.onclick = () => playback(!playing);
  spin.onclick = () => spinning(!orbit.autoRotate);
  reset.onclick = () => {
    playback(false); seek(0); spinning(false);
    dragging=false;
    startShot(0);
  };
  range.oninput = () => { playback(false); seek(range.valueAsNumber); request(); };
  views.forEach((v,i) => v.onclick = () => {
    dragging=false;
    spinning(false);
    startShot(i);
  });
  if (!document.fullscreenEnabled) { full.hidden=true; $('.tools i').hidden=true; }
  full.onclick = async () => {
    if (document.fullscreenElement) await document.exitFullscreen();
    else await document.documentElement.requestFullscreen();
  };
  document.addEventListener('fullscreenchange',() => {
    const active = Boolean(document.fullscreenElement);
    full.setAttribute('aria-pressed',String(active));
    full.title = active ? '退出全屏 (F)' : '全屏 (F)';
  });
  document.addEventListener('keydown', ev => {
    if (loading || ev.ctrlKey || ev.altKey || ev.metaKey || ev.repeat) return;
    if (ev.key.toLowerCase()==='m' && hasFerry) { picking(active==='station'?'ferry':'station'); return; }
    if (ev.key===' ' && ev.target.closest('button,input') && ev.target.matches(':focus-visible')) return;
    if (ev.key.toLowerCase()==='g' && sl.count) { chooseModel(!sl.simple.visible); return; }
    const hotkey = {' ':play,'0':reset,'1':views[0],'2':views[1],'3':views[2],'4':views[3],r:spin,f:full}[ev.key.toLowerCase()];
    if (hotkey && !hotkey.hidden) { ev.preventDefault(); hotkey.click(); }
  });
  document.addEventListener('visibilitychange', () => {
    if (document.hidden) { cancelAnimationFrame(queued); queued=0; }
    else { lastFrame=0; playEpoch = performance.now()-time*1000; request(); }
  });
  await switchModel(hasFerry && location.hash==='#ferry'?'ferry':'station');
  new ResizeObserver(resize).observe(stage);
}
run().catch(err => {
  console.error(err);
  error('模型未能载入。请确认 HTML 文件完整，并使用支持 WebGL 2 的浏览器打开。');
});
})();
