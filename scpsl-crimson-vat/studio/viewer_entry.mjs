import {
  ACESFilmicToneMapping,
  AdditiveBlending,
  BoxGeometry,
  BufferAttribute,
  BufferGeometry,
  CanvasTexture,
  CatmullRomCurve3,
  Clock,
  Color,
  CylinderGeometry,
  DirectionalLight,
  DoubleSide,
  BackSide,
  FogExp2,
  Group,
  HemisphereLight,
  LatheGeometry,
  Mesh,
  MeshStandardMaterial,
  PCFSoftShadowMap,
  PerspectiveCamera,
  PointLight,
  Points,
  PointsMaterial,
  Quaternion,
  RepeatWrapping,
  SRGBColorSpace,
  Scene,
  SphereGeometry,
  TorusGeometry,
  TubeGeometry,
  Vector2,
  Vector3,
  WebGLRenderer,
} from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { buildCrimsonVatScene } from './crimson_vat_scene_builder.mjs';

const THREE = {
  ACESFilmicToneMapping,
  AdditiveBlending,
  BoxGeometry,
  BufferAttribute,
  BufferGeometry,
  CanvasTexture,
  CatmullRomCurve3,
  Clock,
  Color,
  CylinderGeometry,
  DirectionalLight,
  DoubleSide,
  BackSide,
  FogExp2,
  Group,
  HemisphereLight,
  LatheGeometry,
  Mesh,
  MeshStandardMaterial,
  PCFSoftShadowMap,
  PerspectiveCamera,
  PointLight,
  Points,
  PointsMaterial,
  Quaternion,
  RepeatWrapping,
  SRGBColorSpace,
  Scene,
  SphereGeometry,
  TorusGeometry,
  TubeGeometry,
  Vector2,
  Vector3,
  WebGLRenderer,
};

const SCENE_DATA = window.__CV02_PREVIEW__;
const BENCH_DATA = window.__CV02_BENCH__;

const DURATION = SCENE_DATA.summary.durationSec;
const FPS = SCENE_DATA.summary.fps;
const FRAMES = SCENE_DATA.summary.frames;

const canvas = document.getElementById('glCanvas');
const bwCanvas = document.getElementById('bwCanvas');
const bwCtx = bwCanvas.getContext('2d');
const beatBanner = document.getElementById('beatBanner');
const hudStats = document.getElementById('hudStats');
const timeLabel = document.getElementById('timeLabel');
const scrubber = document.getElementById('scrubber');
const playBtn = document.getElementById('playBtn');
const muteBtn = document.getElementById('muteBtn');
const recBtn = document.getElementById('recBtn');
const statusLine = document.getElementById('statusLine');
const kpiRow = document.getElementById('kpiRow');

const renderer = new WebGLRenderer({
  canvas,
  antialias: true,
  powerPreference: 'high-performance',
  preserveDrawingBuffer: true,
});
renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = PCFSoftShadowMap;
renderer.toneMapping = ACESFilmicToneMapping;
renderer.toneMappingExposure = 1.15;
renderer.outputColorSpace = SRGBColorSpace;

const scene = new Scene();
scene.background = new Color(0x07080c);
scene.fog = new FogExp2(0x0c0e14, 0.017);

const box = canvas.parentElement;
const camera = new PerspectiveCamera(47, Math.max(1, box.clientWidth) / Math.max(1, box.clientHeight), 0.1, 90);
const controls = new OrbitControls(camera, canvas);
controls.enableDamping = true;
controls.dampingFactor = 0.08;
controls.maxDistance = 36;
controls.minDistance = 1.5;

// ---------- 1. High-Detail Three.js Scene (RH coordinates) ----------
const highDetailBuild = buildCrimsonVatScene(THREE);
const highDetailRoot = new Group();
highDetailRoot.name = 'HighDetail_CrimsonVat';
while (highDetailBuild.scene.children.length > 0) {
  highDetailRoot.add(highDetailBuild.scene.children[0]);
}
scene.add(highDetailRoot);

// ---------- 2. Exact CV02 SCP:SL AdminToy Primitive Stage (Converted LH -> RH via z -> -z) ----------
const slStageRoot = new Group();
slStageRoot.name = 'SL_AdminToy_Stage';
const slAmbient = new HemisphereLight(0x9fb8d4, 0x260c10, 1.15);
slStageRoot.add(slAmbient);

// 5 Roots matching CV02 binary:
// 0=World_Static, 1=Drone_Left_Hero, 2=Drone_Right_Hero, 3=Vat_Subject_Core, 4=Entry_Blast_Shutter
const slRoots = [new Group(), new Group(), new Group(), new Group(), new Group()];
slRoots.forEach((g, idx) => {
  g.name = `SL_Root_${idx}`;
  slStageRoot.add(g);
});
const tOrigX = -8.75, tOrigY = 2.65, tOrigZ = 12.85, tYaw = -0.60;
const shutterBaseX = tOrigX + 0.05 * Math.sin(tYaw);
const shutterBaseZ = tOrigZ + 0.05 * Math.cos(tYaw);
slRoots[4].position.set(shutterBaseX, tOrigY, shutterBaseZ);
slRoots[4].rotation.y = tYaw;

const unitCube = new BoxGeometry(1, 1, 1);
const unitSphere = new SphereGeometry(0.5, 16, 12);
const unitCyl = new CylinderGeometry(0.5, 0.5, 1, 16);

const slMatCache = new Map();
function getSlMaterial(rgbaInt) {
  if (slMatCache.has(rgbaInt)) return slMatCache.get(rgbaInt);
  const r = (rgbaInt >>> 24) & 255;
  const g = (rgbaInt >>> 16) & 255;
  const b = (rgbaInt >>> 8) & 255;
  const a = rgbaInt & 255;
  const hex = (r << 16) | (g << 8) | b;
  const isBrightRed = r > 220 && g < 110 && b < 100 && a === 255;
  const isWarmGlow = r > 235 && g > 190 && b > 170 && a === 255;
  const isColdLamp = r > 205 && g > 225 && b > 240 && a === 255;
  const isRedVein = r > 115 && g < 35 && b < 35 && a === 255;
  const isGlass = a < 255;
  const matOpts = {
    color: hex,
    roughness: isGlass ? 0.14 : (isBrightRed || isWarmGlow || isColdLamp ? 0.2 : 0.52),
    metalness: isGlass ? 0.14 : 0.42,
    transparent: isGlass,
    opacity: a / 255,
    depthWrite: !isGlass,
    emissive: (isBrightRed || isWarmGlow || isColdLamp) ? hex : (isGlass ? 0x8a070d : (isRedVein ? 0x450609 : 0x000000)),
    emissiveIntensity: (isBrightRed || isWarmGlow) ? 2.1 : (isColdLamp ? 2.0 : (isGlass ? 0.85 : (isRedVein ? 0.55 : 0.0))),
  };
  if (isGlass) matOpts.side = DoubleSide;
  const mat = new MeshStandardMaterial(matOpts);
  slMatCache.set(rgbaInt, mat);
  return mat;
}

const segHighlightMats = [
  new MeshStandardMaterial({ color: 0xf59e0b, emissive: 0x78350f, emissiveIntensity: 0.45, roughness: 0.45 }), // Seg 0: Amber (Tunnel + Shutter + Core Shell)
  new MeshStandardMaterial({ color: 0x38bdf8, emissive: 0x0c4a6e, emissiveIntensity: 0.35, roughness: 0.45 }), // Seg 1: Cyan (Trusses + Catwalk + Watcher + Pumps)
  new MeshStandardMaterial({ color: 0xef4444, emissive: 0x7f1d1d, emissiveIntensity: 0.45, roughness: 0.45 }), // Seg 2: Crimson (Bio-Vat + Canisters + Drones + Subject)
];

const slEntries = [];
const segCounts = [0, 0, 0];
SCENE_DATA.parts.forEach((p) => segCounts[p.s]++);
const segSeen = [0, 0, 0];

SCENE_DATA.parts.forEach((p) => {
  const rankInSeg = segSeen[p.s]++;
  const frac = rankInSeg / Math.max(1, segCounts[p.s]);
  const arriveSec = p.s === 0 ? -0.4 + frac * 0.35 : p.s === 1 ? 0.05 + frac * 1.65 : 1.75 + frac * 2.15;
  const retireSec = (p.f & 1) !== 0 ? 3.35 + frac * 1.35 : 999;

  const posRH = new Vector3(p.p[0], p.p[1], -p.p[2]);
  const quatRH = new Quaternion(-p.q[0], -p.q[1], p.q[2], p.q[3]).normalize();

  if (p.k === 3) {
    const r = (p.rgba >>> 24) & 255;
    const g = (p.rgba >>> 16) & 255;
    const b = (p.rgba >>> 8) & 255;
    const light = new PointLight((r << 16) | (g << 8) | b, p.sz[1] * 18.0, p.sz[0] * 1.15, 2);
    light.position.copy(posRH);
    slRoots[p.r].add(light);
    slEntries.push({
      obj: light,
      isLight: true,
      baseIntensity: p.sz[1] * 18.0,
      channel: p.c,
      lod: p.l,
      seg: p.s,
      retireSeg0: (p.f & 1) !== 0,
      arriveSec,
      retireSec,
      origMat: null,
    });
  } else {
    const geom = p.k === 1 ? unitSphere : p.k === 2 ? unitCyl : unitCube;
    const mat = getSlMaterial(p.rgba);
    const mesh = new Mesh(geom, mat);
    mesh.position.copy(posRH);
    mesh.quaternion.copy(quatRH);
    mesh.scale.set(p.sz[0], p.sz[1], p.sz[2]);
    mesh.castShadow = (p.rgba & 255) === 255;
    mesh.receiveShadow = true;
    slRoots[p.r].add(mesh);
    slEntries.push({
      obj: mesh,
      isLight: false,
      baseIntensity: 0,
      channel: 0,
      lod: p.l,
      seg: p.s,
      retireSeg0: (p.f & 1) !== 0,
      arriveSec,
      retireSec,
      origMat: mat,
    });
  }
});

scene.add(slStageRoot);

// ---------- 3. Synchronized WebAudio 4-Beat Sound Engine ----------
let audioCtx = null;
let isMuted = false;
let droneNode = null;
let lastAudioBeat = { shutter: false, swoop: false, horn1: false, horn2: false, hb: false };

function ensureAudio() {
  if (isMuted) return null;
  if (!audioCtx) {
    const Ctx = window.AudioContext || window.webkitAudioContext;
    if (!Ctx) return null;
    audioCtx = new Ctx();
  }
  if (audioCtx.state === 'suspended') audioCtx.resume();
  return audioCtx;
}

function startDrone() {
  const ctx = ensureAudio();
  if (!ctx || droneNode) return;
  const osc = ctx.createOscillator();
  const gain = ctx.createGain();
  osc.type = 'sawtooth';
  osc.frequency.value = 36.71;
  const filter = ctx.createBiquadFilter();
  filter.type = 'lowpass';
  filter.frequency.value = 105;
  gain.gain.value = 0.065;
  osc.connect(filter).connect(gain).connect(ctx.destination);
  osc.start();
  droneNode = osc;
}

function stopDrone() {
  if (droneNode) {
    try { droneNode.stop(); } catch {}
    droneNode = null;
  }
}

function playShutterLift() {
  const ctx = ensureAudio();
  if (!ctx) return;
  const len = Math.floor(ctx.sampleRate * 1.1);
  const buf = ctx.createBuffer(1, len, ctx.sampleRate);
  const ch = buf.getChannelData(0);
  for (let i = 0; i < len; i++) {
    const u = i / len;
    ch[i] = (Math.random() * 2 - 1) * Math.sin(u * Math.PI) * Math.exp(-u * 1.8) * 0.14;
  }
  const src = ctx.createBufferSource();
  src.buffer = buf;
  const bp = ctx.createBiquadFilter();
  bp.type = 'bandpass';
  bp.frequency.value = 1900;
  bp.Q.value = 1.2;
  src.connect(bp).connect(ctx.destination);
  src.start();
}

function playHorn() {
  const ctx = ensureAudio();
  if (!ctx) return;
  const now = ctx.currentTime;
  [587.33, 415.30].forEach((freq) => {
    const osc = ctx.createOscillator();
    const g = ctx.createGain();
    osc.type = 'sawtooth';
    osc.frequency.setValueAtTime(freq, now);
    osc.frequency.exponentialRampToValueAtTime(freq * 0.88, now + 0.42);
    g.gain.setValueAtTime(0.001, now);
    g.gain.linearRampToValueAtTime(0.075, now + 0.02);
    g.gain.exponentialRampToValueAtTime(0.0008, now + 0.52);
    const lp = ctx.createBiquadFilter();
    lp.type = 'lowpass';
    lp.frequency.value = 1400;
    osc.connect(lp).connect(g).connect(ctx.destination);
    osc.start(now);
    osc.stop(now + 0.55);
  });
}

function playHeartbeat() {
  const ctx = ensureAudio();
  if (!ctx) return;
  const now = ctx.currentTime;
  [0, 0.19].forEach((off, idx) => {
    const osc = ctx.createOscillator();
    const g = ctx.createGain();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(64, now + off);
    osc.frequency.exponentialRampToValueAtTime(29, now + off + 0.36);
    g.gain.setValueAtTime(0.001, now + off);
    g.gain.linearRampToValueAtTime(idx === 0 ? 0.17 : 0.28, now + off + 0.012);
    g.gain.exponentialRampToValueAtTime(0.001, now + off + 0.45);
    osc.connect(g).connect(ctx.destination);
    osc.start(now + off);
    osc.stop(now + off + 0.48);
  });
}

function resetAudioTriggers(t) {
  lastAudioBeat.shutter = t > 0.28;
  lastAudioBeat.horn1 = t > 4.95;
  lastAudioBeat.horn2 = t > 5.90;
  lastAudioBeat.hb = t > 7.78;
}

// ---------- 4. State & Controls ----------
let viewModel = 'HighDetail'; // 'HighDetail' | 'Lite' | 'Standard' | 'UltraLite'
let camMode = 'cinematic';    // 'cinematic' | 'free'
let shadeMode = 'render';     // 'render' | 'segments' | 'wire'
let streamingSim = true;
let playing = true;
let playSpeed = 1.0;
let currentT = 6.95; // Start on the iconic Beat-3 hero crimson bio-vat composition!

function activeLodBit() {
  if (viewModel === 'Standard') return 1;
  if (viewModel === 'UltraLite') return 4;
  return 2;
}

function activeBenchProfile() {
  const nameMap = {
    Standard: 'Optimized_Standard',
    Lite: 'Optimized_Lite_Default',
    UltraLite: 'Optimized_UltraLite',
    HighDetail: 'Optimized_Lite_Default',
  };
  return BENCH_DATA.profiles.find((p) => p.Name === nameMap[viewModel]) || BENCH_DATA.profiles[3];
}

function applyShadingAndModel() {
  const isSL = viewModel !== 'HighDetail';
  highDetailRoot.visible = !isSL;
  slStageRoot.visible = isSL;

  slEntries.forEach((e) => {
    if (e.isLight) return;
    if (shadeMode === 'segments') {
      e.obj.material = segHighlightMats[e.seg];
      e.obj.material.wireframe = false;
    } else if (shadeMode === 'wire') {
      e.obj.material = e.origMat;
      e.obj.material.wireframe = true;
    } else {
      e.obj.material = e.origMat;
      e.obj.material.wireframe = false;
    }
  });

  highDetailRoot.traverse((o) => {
    if (!o.isMesh) return;
    if (Array.isArray(o.material)) o.material.forEach((m) => (m.wireframe = shadeMode === 'wire'));
    else if (o.material) o.material.wireframe = shadeMode === 'wire';
  });

  renderKpis();
  drawBandwidthChart(currentT);
}

function renderKpis() {
  const prof = activeBenchProfile();
  const mono = BENCH_DATA.profiles.find((p) => p.Name === 'Monolithic_Standard_30Hz');
  const naive = BENCH_DATA.profiles.find((p) => p.Name === 'Baseline_Naive547_PerMesh30Hz');
  const peakCutVsMono = (((mono.PeakWindowKBpsPerClient - prof.PeakWindowKBpsPerClient) / mono.PeakWindowKBpsPerClient) * 100).toFixed(1);
  const totCutVsNaive = (((naive.TotalKbPerClient - prof.TotalKbPerClient) / naive.TotalKbPerClient) * 100).toFixed(1);

  kpiRow.innerHTML = `
    <div class="kpi"><span class="kpi-k">当前档位物件数</span><span class="kpi-v">${prof.TotalToysSpawned} <small>预热仅 ${prof.PrewarmToys}</small></span></div>
    <div class="kpi"><span class="kpi-k">1s 峰值带宽/人</span><span class="kpi-v accent">${prof.PeakWindowKBpsPerClient.toFixed(2)} KB/s <small>-${peakCutVsMono}%</small></span></div>
    <div class="kpi"><span class="kpi-k">单帧峰值 (MTU 1200B)</span><span class="kpi-v ok">${prof.PeakTickBytes} B <small>零分片</small></span></div>
    <div class="kpi"><span class="kpi-k">24人服峰值出站</span><span class="kpi-v">${prof.PeakServerMbps24Players.toFixed(2)} Mbps <small>均 ${prof.AvgServerMbps24Players.toFixed(2)}</small></span></div>
    <div class="kpi"><span class="kpi-k">9s 单人总流量</span><span class="kpi-v">${prof.TotalKbPerClient.toFixed(1)} KB <small>较原始 -${totCutVsNaive}%</small></span></div>
    <div class="kpi"><span class="kpi-k">变换/灯光发包</span><span class="kpi-v">${prof.RootSyncPackets} / ${prof.LightSyncPackets} <small>回收 ${prof.EarlyRetiredToys} 件</small></span></div>
  `;
}

function drawBandwidthChart(t) {
  const dpr = window.devicePixelRatio || 1;
  const w = bwCanvas.width = Math.max(200, bwCanvas.clientWidth * dpr);
  const h = bwCanvas.height = Math.max(120, bwCanvas.clientHeight * dpr);
  const ctx = bwCtx;
  ctx.clearRect(0, 0, w, h);

  const padL = 38 * dpr, padR = 12 * dpr, padT = 14 * dpr, padB = 22 * dpr;
  const cw = w - padL - padR;
  const ch = h - padT - padB;

  const mono = BENCH_DATA.profiles.find((p) => p.Name === 'Monolithic_Standard_30Hz');
  const active = activeBenchProfile();
  const maxY = 36;

  ctx.strokeStyle = 'rgba(148,163,184,0.16)';
  ctx.fillStyle = '#94a3b8';
  ctx.font = `${10 * dpr}px ui-monospace, monospace`;
  for (let yv = 0; yv <= maxY; yv += 12) {
    const py = padT + ch * (1 - yv / maxY);
    ctx.beginPath(); ctx.moveTo(padL, py); ctx.lineTo(padL + cw, py); ctx.stroke();
    ctx.fillText(`${yv}K`, 4 * dpr, py + 3 * dpr);
  }

  const labels = ['预热', '0s', '1s', '2s', '3s', '4s', '5s', '6s', '7s', '8s', '9s', '回收'];
  const n = labels.length;
  const xFor = (idx) => padL + (idx / (n - 1)) * cw;

  const drawBand = (i0, i1, color, text) => {
    const x0 = xFor(i0), x1 = xFor(i1);
    ctx.fillStyle = color;
    ctx.fillRect(x0, padT, x1 - x0, ch);
    ctx.fillStyle = 'rgba(226,232,240,0.62)';
    ctx.fillText(text, x0 + 4 * dpr, padT + 10 * dpr);
  };
  drawBand(0, 1, 'rgba(245,158,11,0.12)', 'SEG0');
  drawBand(1, 2.85, 'rgba(56,189,248,0.10)', 'SEG1流式');
  drawBand(2.85, 5.1, 'rgba(239,68,68,0.10)', 'SEG2+回收');

  const plotSeries = (arr, color, dashed, fillAlpha) => {
    ctx.save();
    ctx.strokeStyle = color;
    ctx.lineWidth = (dashed ? 1.5 : 2.4) * dpr;
    if (dashed) ctx.setLineDash([4 * dpr, 4 * dpr]);
    ctx.beginPath();
    arr.forEach((v, i) => {
      const px = xFor(i);
      const py = padT + ch * (1 - Math.min(maxY, v) / maxY);
      if (i === 0) ctx.moveTo(px, py); else ctx.lineTo(px, py);
    });
    ctx.stroke();
    if (fillAlpha > 0) {
      ctx.lineTo(xFor(arr.length - 1), padT + ch);
      ctx.lineTo(xFor(0), padT + ch);
      ctx.closePath();
      ctx.fillStyle = color.replace('1)', `${fillAlpha})`);
      ctx.fill();
    }
    ctx.restore();
  };

  plotSeries(mono.PerSecondKBps, 'rgba(148,163,184,0.85)', true, 0);
  plotSeries(active.PerSecondKBps, 'rgba(239,68,68,1)', false, 0.16);

  ctx.fillStyle = '#94a3b8';
  for (let i = 0; i < n; i += 2) {
    ctx.fillText(labels[i], xFor(i) - 8 * dpr, h - 5 * dpr);
  }

  const playIdx = 1 + (t / DURATION) * 9;
  const playX = xFor(playIdx);
  ctx.strokeStyle = '#f8fafc';
  ctx.lineWidth = 1.6 * dpr;
  ctx.beginPath(); ctx.moveTo(playX, padT); ctx.lineTo(playX, padT + ch); ctx.stroke();
}

function smootherstep(x) {
  const u = Math.max(0, Math.min(1, x));
  return u * u * u * (u * (u * 6 - 15) + 10);
}

function updateSceneAt(t) {
  const fFloat = Math.max(0, Math.min(FRAMES - 1, t * FPS));
  const f0 = Math.floor(fFloat);
  const f1 = Math.min(FRAMES - 1, f0 + 1);
  const alpha = fFloat - f0;

  const c0 = SCENE_DATA.camera[f0];
  const c1 = SCENE_DATA.camera[f1];
  const camPos = new Vector3(
    c0.p[0] + (c1.p[0] - c0.p[0]) * alpha,
    c0.p[1] + (c1.p[1] - c0.p[1]) * alpha,
    c0.p[2] + (c1.p[2] - c0.p[2]) * alpha
  );
  const camTgt = new Vector3(
    c0.tgt[0] + (c1.tgt[0] - c0.tgt[0]) * alpha,
    c0.tgt[1] + (c1.tgt[1] - c0.tgt[1]) * alpha,
    c0.tgt[2] + (c1.tgt[2] - c0.tgt[2]) * alpha
  );
  const fov = c0.fov + (c1.fov - c0.fov) * alpha;

  if (camMode === 'cinematic') {
    camera.position.copy(camPos);
    controls.target.copy(camTgt);
    camera.lookAt(camTgt);
    camera.fov = fov;
    camera.updateProjectionMatrix();
  }

  const shutterOpen = t < 0.22 ? 0 : t > 1.95 ? 1 : smootherstep((t - 0.22) / 1.73);
  const sampleCh = (ch) => {
    const arr = SCENE_DATA.lightCurves[ch];
    return arr[f0] + (arr[f1] - arr[f0]) * alpha;
  };
  const coldK = sampleCh(2);
  const crimsonK = sampleCh(3);

  // Update HighDetail Rig
  highDetailBuild.rig.setShutterOpen(shutterOpen);
  highDetailBuild.rig.setColdLight(coldK);
  highDetailBuild.rig.setCrimsonSurge(crimsonK);
  highDetailBuild.rig.updateMotion(t);

  // Update SL AdminToy Stage (Exact 5-root motion + 3-segment streaming + Seg0 shutter retirement!)
  const u = Math.min(1, Math.max(0, t / 9.0));
  slRoots[1].position.set(
    -7.4 + u * 1.45 + Math.sin(t * 1.3) * 0.22,
    8.45 - u * 0.85 + Math.cos(t * 1.7) * 0.18,
    5.80 - u * 0.90
  );
  slRoots[1].rotation.set(0, 0.52 + Math.sin(t * 0.7) * 0.16, Math.sin(t * 1.1) * 0.08);

  slRoots[2].position.set(
    7.80 - u * 1.65 + Math.cos(t * 1.2) * 0.20,
    4.65 + u * 0.65 + Math.sin(t * 1.5) * 0.16,
    4.50 - u * 0.85
  );
  slRoots[2].rotation.set(0, -0.75 + Math.cos(t * 0.8) * 0.16, -Math.sin(t * 1.0) * 0.08);

  slRoots[3].position.set(0, 6.55 + Math.sin(t * 1.15) * 0.14, 0);
  slRoots[3].rotation.set(0, Math.sin(t * 0.42) * 0.18 + Math.max(0, t - 7.4) * 0.16, 0);

  slRoots[4].position.set(shutterBaseX, tOrigY + shutterOpen * 3.45, shutterBaseZ);

  const lodBit = activeLodBit();
  let visibleCount = 0;
  let retiredCount = 0;
  for (let i = 0; i < slEntries.length; i++) {
    const e = slEntries[i];
    if ((e.lod & lodBit) === 0) {
      e.obj.visible = false;
      continue;
    }
    const arrived = !streamingSim || t >= e.arriveSec;
    const retired = streamingSim && t >= e.retireSec;
    if (retired) retiredCount++;
    const vis = arrived && !retired;
    e.obj.visible = vis;
    if (vis) {
      visibleCount++;
      if (e.isLight && e.channel > 0) {
        e.obj.intensity = e.baseIntensity * sampleCh(e.channel);
      }
    }
  }

  let beatText = '01 // 防爆闸门泄压升起';
  let segBadge = 'SEG-0 预热就绪 · SEG-1 门后流式加载中';
  if (t >= 7.4) {
    beatText = '04 // SECTOR 09 · 舱内人形受试体苏醒';
    segBadge = `全段就绪 · SEG-0 门后已提前回收 (${retiredCount} 件)`;
  } else if (t >= 4.6) {
    beatText = '03 // 猩红培养舱过载亮灯 · 仰拍推进';
    segBadge = `SEG-2 已就绪 · SEG-0 提前回收中 (${retiredCount} 件)`;
  } else if (t >= 2.0) {
    beatText = '02 // 天桥纵深 · 机械蜘蛛无人机掠境';
    segBadge = t < 3.35 ? 'SEG-1 完成 · SEG-2 异步流式预热中' : '过门完成 · SEG-0 闸门通道开始提前回收';
  }

  beatBanner.innerHTML = `<strong>${beatText}</strong>`;
  hudStats.textContent = viewModel === 'HighDetail'
    ? '高模合批版 · 25 Draw Calls · 627 KB GLB'
    : `SL ${viewModel} · 在网 ${visibleCount} 件 · ${segBadge}`;
  timeLabel.textContent = `${t.toFixed(2)}s / ${DURATION.toFixed(1)}s`;
  scrubber.value = String(Math.round((t / DURATION) * 1000));
  drawBandwidthChart(t);
}

// ---------- 5. Wire UI Buttons ----------
document.querySelectorAll('[data-model]').forEach((btn) => {
  btn.addEventListener('click', () => {
    viewModel = btn.dataset.model;
    document.querySelectorAll('[data-model]').forEach((b) => b.classList.toggle('active', b.dataset.model === viewModel));
    applyShadingAndModel();
    updateSceneAt(currentT);
  });
});

document.querySelectorAll('[data-cam]').forEach((btn) => {
  btn.addEventListener('click', () => {
    camMode = btn.dataset.cam;
    document.querySelectorAll('[data-cam]').forEach((b) => b.classList.toggle('active', b.dataset.cam === camMode));
    if (camMode === 'free') {
      camera.position.set(-10.8, 11.2, 11.4);
      controls.target.set(0, 5.5, 0.5);
      camera.fov = 52;
      camera.updateProjectionMatrix();
      controls.update();
    }
    updateSceneAt(currentT);
  });
});

document.querySelectorAll('[data-shade]').forEach((btn) => {
  btn.addEventListener('click', () => {
    shadeMode = btn.dataset.shade;
    document.querySelectorAll('[data-shade]').forEach((b) => b.classList.toggle('active', b.dataset.shade === shadeMode));
    applyShadingAndModel();
  });
});

document.querySelectorAll('[data-beat]').forEach((btn) => {
  btn.addEventListener('click', () => {
    currentT = Number(btn.dataset.beat);
    resetAudioTriggers(currentT);
    updateSceneAt(currentT);
  });
});

document.querySelectorAll('[data-speed]').forEach((btn) => {
  btn.addEventListener('click', () => {
    playSpeed = Number(btn.dataset.speed);
    document.querySelectorAll('[data-speed]').forEach((b) => b.classList.toggle('active', Number(b.dataset.speed) === playSpeed));
  });
});

document.getElementById('streamToggle').addEventListener('change', (ev) => {
  streamingSim = ev.target.checked;
  updateSceneAt(currentT);
});

playBtn.addEventListener('click', () => {
  playing = !playing;
  playBtn.textContent = playing ? '暂停' : '播放';
  if (playing) {
    if (currentT >= DURATION - 0.05) { currentT = 0; resetAudioTriggers(0); }
    startDrone();
  } else {
    stopDrone();
  }
});

document.getElementById('restartBtn').addEventListener('click', () => {
  currentT = 0;
  playing = true;
  playBtn.textContent = '暂停';
  resetAudioTriggers(0);
  startDrone();
  updateSceneAt(0);
});

muteBtn.addEventListener('click', () => {
  isMuted = !isMuted;
  muteBtn.textContent = isMuted ? '取消静音' : '静音';
  if (isMuted) stopDrone();
  else if (playing) startDrone();
});

scrubber.addEventListener('input', () => {
  currentT = (Number(scrubber.value) / 1000) * DURATION;
  resetAudioTriggers(currentT);
  updateSceneAt(currentT);
});

let mediaRecorder = null;
recBtn.addEventListener('click', () => {
  if (mediaRecorder && mediaRecorder.state === 'recording') return;
  if (typeof MediaRecorder === 'undefined' || !canvas.captureStream) {
    statusLine.textContent = '当前浏览器不支持 MediaRecorder 录制。';
    return;
  }
  const chunks = [];
  const stream = canvas.captureStream(30);
  const mime = MediaRecorder.isTypeSupported('video/webm;codecs=vp9') ? 'video/webm;codecs=vp9' : 'video/webm';
  mediaRecorder = new MediaRecorder(stream, { mimeType: mime, videoBitsPerSecond: 6_000_000 });
  mediaRecorder.ondataavailable = (e) => { if (e.data.size > 0) chunks.push(e.data); };
  mediaRecorder.onstop = () => {
    const blob = new Blob(chunks, { type: mime });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `crimson_vat_${viewModel.toLowerCase()}_9s.webm`;
    a.click();
    setTimeout(() => URL.revokeObjectURL(url), 2000);
    recBtn.textContent = '录制 9s 视频';
    statusLine.textContent = `已导出 9 秒入场视频 (${(blob.size / 1024).toFixed(0)} KB WebM)`;
  };
  camMode = 'cinematic';
  document.querySelectorAll('[data-cam]').forEach((b) => b.classList.toggle('active', b.dataset.cam === 'cinematic'));
  currentT = 0;
  playSpeed = 1.0;
  playing = true;
  playBtn.textContent = '暂停';
  resetAudioTriggers(0);
  mediaRecorder.start();
  recBtn.textContent = '录制中 (0–9s)...';
  statusLine.textContent = '正在以 30fps 录制完整 9 秒四拍猩红培养舱入场视频...';
});

window.addEventListener('keydown', (e) => {
  if (e.code === 'Space') { e.preventDefault(); playBtn.click(); }
  else if (e.key === 'r' || e.key === 'R') document.getElementById('restartBtn').click();
  else if (e.key === 'm' || e.key === 'M') muteBtn.click();
  else if (e.key === ',') { playing = false; playBtn.textContent = '播放'; currentT = Math.max(0, currentT - 1 / 30); updateSceneAt(currentT); }
  else if (e.key === '.') { playing = false; playBtn.textContent = '播放'; currentT = Math.min(DURATION, currentT + 1 / 30); updateSceneAt(currentT); }
});

function resize() {
  const w = Math.max(320, box.clientWidth);
  const h = Math.max(220, box.clientHeight);
  renderer.setSize(w, h, false);
  camera.aspect = w / h;
  camera.updateProjectionMatrix();
  drawBandwidthChart(currentT);
}
resize();
window.addEventListener('resize', resize);

window.__CRIMSONVAT_VIEWER__ = {
  setState({ t, model, cam, shade, stream, pause }) {
    if (model) { viewModel = model; document.querySelectorAll('[data-model]').forEach((b) => b.classList.toggle('active', b.dataset.model === viewModel)); }
    if (cam) { camMode = cam; document.querySelectorAll('[data-cam]').forEach((b) => b.classList.toggle('active', b.dataset.cam === camMode)); }
    if (shade) { shadeMode = shade; document.querySelectorAll('[data-shade]').forEach((b) => b.classList.toggle('active', b.dataset.shade === shadeMode)); }
    if (typeof stream === 'boolean') streamingSim = stream;
    if (typeof pause === 'boolean') playing = !pause;
    applyShadingAndModel();
    if (typeof t === 'number') currentT = t;
    updateSceneAt(currentT);
    renderer.render(scene, camera);
  },
};

if (window.self === window.top) {
  document.documentElement.style.background = '#07080c';
  document.body.style.background = '#07080c';
}

applyShadingAndModel();
resetAudioTriggers(currentT);
updateSceneAt(currentT);

const clock = new Clock();
function tick() {
  requestAnimationFrame(tick);
  const dt = Math.min(clock.getDelta(), 0.05);
  if (playing) {
    currentT += dt * playSpeed;
    if (!isMuted && audioCtx && audioCtx.state === 'running') {
      if (!lastAudioBeat.shutter && currentT >= 0.28) { lastAudioBeat.shutter = true; playShutterLift(); }
      if (!lastAudioBeat.horn1 && currentT >= 4.95) { lastAudioBeat.horn1 = true; playHorn(); }
      if (!lastAudioBeat.horn2 && currentT >= 5.90) { lastAudioBeat.horn2 = true; playHorn(); }
      if (!lastAudioBeat.hb && currentT >= 7.78) { lastAudioBeat.hb = true; playHeartbeat(); }
    }
    if (currentT >= DURATION) {
      if (mediaRecorder && mediaRecorder.state === 'recording') {
        currentT = DURATION;
        updateSceneAt(currentT);
        mediaRecorder.stop();
        playing = false;
        playBtn.textContent = '播放';
        stopDrone();
      } else {
        currentT = 0;
        resetAudioTriggers(0);
      }
    }
    updateSceneAt(currentT);
  }
  if (camMode === 'free') controls.update();
  renderer.render(scene, camera);
}
tick();
