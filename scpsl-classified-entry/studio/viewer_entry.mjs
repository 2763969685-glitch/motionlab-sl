import {
  ACESFilmicToneMapping,
  AdditiveBlending,
  AmbientLight,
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
  FogExp2,
  Group,
  HemisphereLight,
  IcosahedronGeometry,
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
import { buildScpSlScene } from './scp_sl_scene_builder.mjs';

const THREE = {
  ACESFilmicToneMapping,
  AdditiveBlending,
  AmbientLight,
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
  FogExp2,
  Group,
  HemisphereLight,
  IcosahedronGeometry,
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

const SCENE_DATA = window.__CL02_PREVIEW__;
const BENCH_DATA = window.__CL02_BENCH__;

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
renderer.toneMappingExposure = 1.12;
renderer.outputColorSpace = SRGBColorSpace;

const scene = new Scene();
scene.background = new Color(0x090b0f);
scene.fog = new FogExp2(0x0d1016, 0.026);

const box = canvas.parentElement;
const camera = new PerspectiveCamera(52, Math.max(1, box.clientWidth) / Math.max(1, box.clientHeight), 0.1, 80);
const controls = new OrbitControls(camera, canvas);
controls.enableDamping = true;
controls.dampingFactor = 0.08;
controls.maxDistance = 30;
controls.minDistance = 1.2;

// ---------- 1. High-Detail Three.js Reference Scene (RH coordinates, zBack=-2.4, zAirlock=+13.4) ----------
const highDetailBuild = buildScpSlScene(THREE);
const highDetailRoot = new Group();
highDetailRoot.name = 'HighDetail_Container';
while (highDetailBuild.scene.children.length > 0) {
  highDetailRoot.add(highDetailBuild.scene.children[0]);
}
scene.add(highDetailRoot);

// ---------- 2. Exact CL02 SCP:SL AdminToy Primitive Stage (Converted LH -> RH via z -> -z) ----------
const slStageRoot = new Group();
slStageRoot.name = 'SL_AdminToy_Stage';
const slAmbient = new HemisphereLight(0xcfe0f5, 0x161215, 0.55);
slStageRoot.add(slAmbient);

const slRoots = [new Group(), new Group(), new Group(), new Group(), new Group()];
slRoots.forEach((g, idx) => {
  g.name = `SL_Root_${idx}`;
  slStageRoot.add(g);
});
// Root 3 & 4 sit at anomaly center (0, 2.46, 0); Root 1 & 2 at airlock doors z_rh = +13.4
slRoots[1].position.set(-0.86, 0, 13.4);
slRoots[2].position.set(0.86, 0, 13.4);
slRoots[3].position.set(0, 2.46, 0);
slRoots[4].position.set(0, 2.46, 0);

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
  const isBrightEmissive = (r > 215 && g < 45 && b < 45 && a === 255) || (r > 210 && g > 225 && b > 240);
  const isRedPanel = (r > 130 && g < 30 && b < 30 && a === 255);
  const matOpts = {
    color: hex,
    roughness: a < 255 ? 0.12 : (isBrightEmissive ? 0.2 : 0.58),
    metalness: a < 255 ? 0.15 : 0.28,
    transparent: a < 255,
    opacity: a / 255,
    depthWrite: a === 255,
    emissive: isBrightEmissive ? hex : (isRedPanel ? 0x6e080d : 0x000000),
    emissiveIntensity: isBrightEmissive ? 1.8 : (isRedPanel ? 0.9 : 0.0),
  };
  if (a < 255) matOpts.side = DoubleSide;
  const mat = new MeshStandardMaterial(matOpts);
  slMatCache.set(rgbaInt, mat);
  return mat;
}

const segHighlightMats = [
  new MeshStandardMaterial({ color: 0xf59e0b, emissive: 0x78350f, emissiveIntensity: 0.45, roughness: 0.45 }), // Seg 0: Amber (Airlock + Core Shell)
  new MeshStandardMaterial({ color: 0x38bdf8, emissive: 0x0c4a6e, emissiveIntensity: 0.35, roughness: 0.45 }), // Seg 1: Cyan (Interior + Conduits + Hazmat)
  new MeshStandardMaterial({ color: 0xef4444, emissive: 0x7f1d1d, emissiveIntensity: 0.45, roughness: 0.45 }), // Seg 2: Crimson (Containment + Pods + Anomaly)
];

// Build every CL02 AdminToy with exact segment index & streaming arrival timestamp!
const slEntries = [];
const segCounts = [0, 0, 0];
SCENE_DATA.parts.forEach((p) => segCounts[p.s]++);
const segSeen = [0, 0, 0];

SCENE_DATA.parts.forEach((p) => {
  const rankInSeg = segSeen[p.s]++;
  const frac = rankInSeg / Math.max(1, segCounts[p.s]);
  // Arrival time mirrors Stage.cs non-overlapping 3-segment pacer schedule!
  const arriveSec = p.s === 0 ? -0.4 + frac * 0.35 : p.s === 1 ? 0.05 + frac * 1.65 : 1.75 + frac * 2.15;
  const retireSec = (p.f & 1) !== 0 ? 3.35 + frac * 1.4 : 999;

  // Convert Unity LH local pos & quaternion back to Three.js RH (z -> -z, q -> (-qx, -qy, qz, qw))
  const posRH = new Vector3(p.p[0], p.p[1], -p.p[2]);
  const quatRH = new Quaternion(-p.q[0], -p.q[1], p.q[2], p.q[3]).normalize();

  if (p.k === 3) {
    const r = (p.rgba >>> 24) & 255;
    const g = (p.rgba >>> 16) & 255;
    const b = (p.rgba >>> 8) & 255;
    const light = new PointLight((r << 16) | (g << 8) | b, p.sz[1] * 11.5, p.sz[0] * 1.15, 2);
    light.position.copy(posRH);
    slRoots[p.r].add(light);
    slEntries.push({
      obj: light,
      isLight: true,
      baseIntensity: p.sz[1] * 11.5,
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
    mesh.castShadow = p.k !== 3 && (p.rgba & 255) === 255;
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
let droneGain = null;
let lastAudioBeat = { hiss: false, alarm1: false, alarm2: false, hb: false };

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
  osc.frequency.value = 41.2;
  const filter = ctx.createBiquadFilter();
  filter.type = 'lowpass';
  filter.frequency.value = 115;
  gain.gain.value = 0.06;
  osc.connect(filter).connect(gain).connect(ctx.destination);
  osc.start();
  droneNode = osc;
  droneGain = gain;
}

function stopDrone() {
  if (droneNode) {
    try { droneNode.stop(); } catch {}
    droneNode = null;
    droneGain = null;
  }
}

function playHiss() {
  const ctx = ensureAudio();
  if (!ctx) return;
  const len = Math.floor(ctx.sampleRate * 0.9);
  const buf = ctx.createBuffer(1, len, ctx.sampleRate);
  const ch = buf.getChannelData(0);
  for (let i = 0; i < len; i++) {
    const u = i / len;
    ch[i] = (Math.random() * 2 - 1) * Math.sin(u * Math.PI) * Math.exp(-u * 2.4) * 0.14;
  }
  const src = ctx.createBufferSource();
  src.buffer = buf;
  const bp = ctx.createBiquadFilter();
  bp.type = 'bandpass';
  bp.frequency.value = 2800;
  bp.Q.value = 1.4;
  src.connect(bp).connect(ctx.destination);
  src.start();
}

function playKlaxon() {
  const ctx = ensureAudio();
  if (!ctx) return;
  const now = ctx.currentTime;
  [880, 622.25].forEach((freq) => {
    const osc = ctx.createOscillator();
    const g = ctx.createGain();
    osc.type = 'sawtooth';
    osc.frequency.setValueAtTime(freq, now);
    osc.frequency.exponentialRampToValueAtTime(freq * 0.86, now + 0.36);
    g.gain.setValueAtTime(0.001, now);
    g.gain.linearRampToValueAtTime(0.08, now + 0.015);
    g.gain.exponentialRampToValueAtTime(0.0008, now + 0.44);
    const lp = ctx.createBiquadFilter();
    lp.type = 'lowpass';
    lp.frequency.value = 1900;
    osc.connect(lp).connect(g).connect(ctx.destination);
    osc.start(now);
    osc.stop(now + 0.46);
  });
}

function playHeartbeat() {
  const ctx = ensureAudio();
  if (!ctx) return;
  const now = ctx.currentTime;
  [0, 0.17].forEach((off, idx) => {
    const osc = ctx.createOscillator();
    const g = ctx.createGain();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(72, now + off);
    osc.frequency.exponentialRampToValueAtTime(32, now + off + 0.34);
    g.gain.setValueAtTime(0.001, now + off);
    g.gain.linearRampToValueAtTime(idx === 0 ? 0.16 : 0.28, now + off + 0.012);
    g.gain.exponentialRampToValueAtTime(0.001, now + off + 0.42);
    osc.connect(g).connect(ctx.destination);
    osc.start(now + off);
    osc.stop(now + off + 0.45);
  });
}

function resetAudioTriggers(t) {
  lastAudioBeat.hiss = t > 0.35;
  lastAudioBeat.alarm1 = t > 4.95;
  lastAudioBeat.alarm2 = t > 5.85;
  lastAudioBeat.hb = t > 7.80;
}

// ---------- 4. State & Controls ----------
let viewModel = 'Lite'; // 'Lite' | 'Standard' | 'UltraLite' | 'HighDetail'
let camMode = 'cinematic'; // 'cinematic' | 'free'
let shadeMode = 'render'; // 'render' | 'segments' | 'wire'
let streamingSim = true;
let playing = true;
let playSpeed = 1.0;
let currentT = 0.0;

function activeLodBit() {
  if (viewModel === 'Standard') return 1;
  if (viewModel === 'UltraLite') return 4;
  return 2; // Lite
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
  const naive = BENCH_DATA.profiles.find((p) => p.Name === 'Baseline_Naive426_PerMesh30Hz');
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
  const w = bwCanvas.width = bwCanvas.clientWidth * (window.devicePixelRatio || 1);
  const h = bwCanvas.height = bwCanvas.clientHeight * (window.devicePixelRatio || 1);
  const ctx = bwCtx;
  ctx.clearRect(0, 0, w, h);

  const dpr = window.devicePixelRatio || 1;
  const padL = 38 * dpr, padR = 12 * dpr, padT = 14 * dpr, padB = 22 * dpr;
  const cw = w - padL - padR;
  const ch = h - padT - padB;

  const mono = BENCH_DATA.profiles.find((p) => p.Name === 'Monolithic_Standard_30Hz');
  const active = activeBenchProfile();
  const maxY = 30; // KB/s scale cleanly shows Monolithic (27.7) vs Optimized (5.4 - 10.1)

  // Grid & Y labels
  ctx.strokeStyle = 'rgba(148,163,184,0.16)';
  ctx.fillStyle = '#94a3b8';
  ctx.font = `${10 * dpr}px ui-monospace, monospace`;
  for (let yv = 0; yv <= maxY; yv += 10) {
    const py = padT + ch * (1 - yv / maxY);
    ctx.beginPath(); ctx.moveTo(padL, py); ctx.lineTo(padL + cw, py); ctx.stroke();
    ctx.fillText(`${yv}K`, 4 * dpr, py + 3 * dpr);
  }

  // X buckets: index 0 = Pre(-1s), 1..9 = 0..8s, 10 = 9s, 11 = Tear
  const labels = ['预热', '0s', '1s', '2s', '3s', '4s', '5s', '6s', '7s', '8s', '9s', '回收'];
  const n = labels.length;
  const xFor = (idx) => padL + (idx / (n - 1)) * cw;

  // Segment highlight bands
  const drawBand = (i0, i1, color, text) => {
    const x0 = xFor(i0), x1 = xFor(i1);
    ctx.fillStyle = color;
    ctx.fillRect(x0, padT, x1 - x0, ch);
    ctx.fillStyle = 'rgba(226,232,240,0.62)';
    ctx.fillText(text, x0 + 4 * dpr, padT + 10 * dpr);
  };
  drawBand(0, 1, 'rgba(245,158,11,0.12)', 'SEG0');
  drawBand(1, 2.8, 'rgba(56,189,248,0.10)', 'SEG1流式');
  drawBand(2.8, 5.1, 'rgba(239,68,68,0.10)', 'SEG2+回收');

  // Monolithic baseline curve (dashed grey)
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

  // X axis labels
  ctx.fillStyle = '#94a3b8';
  for (let i = 0; i < n; i += 2) {
    ctx.fillText(labels[i], xFor(i) - 8 * dpr, h - 5 * dpr);
  }

  // Live playhead
  const playIdx = 1 + (t / DURATION) * 9;
  const playX = xFor(playIdx);
  ctx.strokeStyle = '#f8fafc';
  ctx.lineWidth = 1.6 * dpr;
  ctx.beginPath(); ctx.moveTo(playX, padT); ctx.lineTo(playX, padT + ch); ctx.stroke();
}

function updateSceneAt(t) {
  const fFloat = Math.max(0, Math.min(FRAMES - 1, t * FPS));
  const f0 = Math.floor(fFloat);
  const f1 = Math.min(FRAMES - 1, f0 + 1);
  const alpha = fFloat - f0;

  // Interpolate exact camera pos & target (convert LH -> RH via z -> -z)
  const c0 = SCENE_DATA.camera[f0];
  const c1 = SCENE_DATA.camera[f1];
  const camPos = new Vector3(
    c0.pos[0] + (c1.pos[0] - c0.pos[0]) * alpha,
    c0.pos[1] + (c1.pos[1] - c0.pos[1]) * alpha,
    -(c0.pos[2] + (c1.pos[2] - c0.pos[2]) * alpha)
  );
  const camTgt = new Vector3(
    c0.tgt[0] + (c1.tgt[0] - c0.tgt[0]) * alpha,
    c0.tgt[1] + (c1.tgt[1] - c0.tgt[1]) * alpha,
    -(c0.tgt[2] + (c1.tgt[2] - c0.tgt[2]) * alpha)
  );

  if (camMode === 'cinematic') {
    camera.position.copy(camPos);
    controls.target.copy(camTgt);
    camera.lookAt(camTgt);
    camera.fov = t < 4.5 ? 51 : 51 - Math.min(1, (t - 4.5) / 3.0) * 11;
    camera.updateProjectionMatrix();
  }

  // Door open & Light curves (exact CL02 timeline)
  const doorOpen = SCENE_DATA.doorCurve[f0] + (SCENE_DATA.doorCurve[f1] - SCENE_DATA.doorCurve[f0]) * alpha;
  const sampleCh = (ch) => {
    const arr = SCENE_DATA.lightCurves[ch];
    return arr[f0] + (arr[f1] - arr[f0]) * alpha;
  };
  const whiteK = sampleCh(2);
  const crimsonK = sampleCh(3);

  // Update High-Detail Rig
  highDetailBuild.rig.setDoorOpen(doorOpen);
  highDetailBuild.rig.setWhiteLightIntensity(whiteK);
  highDetailBuild.rig.setCrimsonIntensity(crimsonK);
  highDetailBuild.rig.updateIdle(t);

  // Update SL AdminToy Stage (Exact LOD + Live 3-Segment Streaming + Early Seg-0 Retirement!)
  slRoots[1].position.x = -0.86 - doorOpen * 1.69;
  slRoots[2].position.x = 0.86 + doorOpen * 1.69;
  const hbBob = 0.045 * Math.exp(-Math.pow((t - 7.95) / 0.18, 2));
  slRoots[3].position.y = 2.46 + Math.sin(t * 1.35) * 0.055 + hbBob;
  slRoots[3].rotation.set(Math.sin(t * 0.72) * 0.09, -t * 0.28, Math.cos(t * 0.55) * 0.05);
  slRoots[4].rotation.y = t * 0.14;

  const lodBit = activeLodBit();
  let visibleCount = 0;
  let retiredCount = 0;
  for (let i = 0; i < slEntries.length; i++) {
    const e = slEntries[i];
    const inLod = (e.lod & lodBit) !== 0;
    if (!inLod) {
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

  // Update Beat HUD & Streaming Status
  let beatText = '01 // 气密闸门泄压开启';
  let segBadge = 'SEG-0 预热就绪 · SEG-1 门后流式加载中';
  if (t >= 7.5) {
    beatText = '04 // 绝对保密 · 异常体收容锁定';
    segBadge = `全段就绪 · SEG-0 门后提前回收 (${retiredCount} 件已释放)`;
  } else if (t >= 4.5) {
    beatText = '03 // 收容红光告警启动 · 推镜锁定';
    segBadge = `SEG-2 已就绪 · SEG-0 提前回收中 (${retiredCount} 件释放)`;
  } else if (t >= 2.0) {
    beatText = '02 // SITE-02 无菌收容区低机位穿行';
    segBadge = t < 3.3 ? 'SEG-1 完成 · SEG-2 异步流式预热中' : `过门完成 · SEG-0 门后开始提前回收`;
  }

  beatBanner.innerHTML = `<strong>${beatText}</strong>`;
  hudStats.textContent = viewModel === 'HighDetail'
    ? '高模合并版 · 35 Draw Calls · 849 KB GLB'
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
      camera.position.set(-10.5, 8.2, 13.8);
      controls.target.set(0, 2.2, 4.5);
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

// One-click 9s WebM video recording right from the WebGL canvas!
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
    a.download = `classified_entry_${viewModel.toLowerCase()}_9s.webm`;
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
  statusLine.textContent = '正在以 30fps 录制完整 9 秒四拍入场动画...';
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

// Expose deterministic inspection API for headless/automated screenshot verification
window.__CLASSIFIED_VIEWER__ = {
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
  document.documentElement.style.background = '#080a0f';
  document.body.style.background = '#080a0f';
}

const initParams = new URLSearchParams(location.search);
if (initParams.get('model')) {
  const m = initParams.get('model');
  if (['Lite', 'Standard', 'UltraLite', 'HighDetail'].includes(m)) {
    viewModel = m;
    document.querySelectorAll('[data-model]').forEach((b) => b.classList.toggle('active', b.dataset.model === viewModel));
  }
}
if (initParams.get('shade')) {
  const sh = initParams.get('shade');
  if (['render', 'segments', 'wire'].includes(sh)) {
    shadeMode = sh;
    document.querySelectorAll('[data-shade]').forEach((b) => b.classList.toggle('active', b.dataset.shade === shadeMode));
  }
}
if (initParams.get('t') !== null) {
  currentT = Math.max(0, Math.min(DURATION, Number(initParams.get('t')) || 0));
}
if (initParams.get('pause') === '1') {
  playing = false;
  playBtn.textContent = '播放';
}

applyShadingAndModel();
updateSceneAt(currentT);

const clock = new Clock();
function tick() {
  requestAnimationFrame(tick);
  const dt = Math.min(clock.getDelta(), 0.05);
  if (playing) {
    currentT += dt * playSpeed;
    if (!isMuted && audioCtx && audioCtx.state === 'running') {
      if (!lastAudioBeat.hiss && currentT >= 0.32) { lastAudioBeat.hiss = true; playHiss(); }
      if (!lastAudioBeat.alarm1 && currentT >= 4.95) { lastAudioBeat.alarm1 = true; playKlaxon(); }
      if (!lastAudioBeat.alarm2 && currentT >= 5.85) { lastAudioBeat.alarm2 = true; playKlaxon(); }
      if (!lastAudioBeat.hb && currentT >= 7.80) { lastAudioBeat.hb = true; playHeartbeat(); }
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
