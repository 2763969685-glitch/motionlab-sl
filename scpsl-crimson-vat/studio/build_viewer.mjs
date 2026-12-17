// Builds offline single-file release/CrimsonVat.html
// Bundles tree-shaken Three.js + OrbitControls + exact CV02 preview data + real C# bandwidth benchmark JSON.

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const studioDir = path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1'));
const projectDir = path.resolve(studioDir, '..');
const releaseDir = path.join(projectDir, 'release');
const tmpModules = path.join(os.tmpdir(), 'scp_sl_bundler', 'node_modules');

const esbuild = await import(pathToFileURL(path.join(tmpModules, 'esbuild', 'lib', 'main.js')).href);

const previewJson = fs.readFileSync(path.join(studioDir, 'scene_preview_data.json'), 'utf8');
const benchJson = fs.readFileSync(path.join(studioDir, 'bandwidth_benchmark.json'), 'utf8');

const result = await esbuild.build({
  entryPoints: [path.join(studioDir, 'viewer_entry.mjs')],
  bundle: true,
  minify: true,
  format: 'iife',
  target: ['es2020'],
  write: false,
  nodePaths: [tmpModules],
  alias: {
    'three/addons/controls/OrbitControls.js': path.join(tmpModules, 'three', 'examples', 'jsm', 'controls', 'OrbitControls.js'),
  },
});

const jsBundle = result.outputFiles[0].text.replace(/<\/script>/gi, '<\\/script>');
const safePreview = previewJson.replace(/<\/script>/gi, '<\\/script>');
const safeBench = benchJson.replace(/<\/script>/gi, '<\\/script>');

const html = `<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width,initial-scale=1" />
<title>BIO-VAT SECTOR 09 · 猩红培养舱 SCP:SL 低带宽三维入场查看器</title>
<style>
  :root {
    --card: #12161e;
    --secondary: #1b212d;
    --foreground: #e5ebf3;
    --muted-foreground: #94a3b8;
    --border: rgba(148,163,184,0.22);
    --primary: #dc2626;
    --radius: 10px;
    --font-mono: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
    --font-sans: system-ui, -apple-system, "Segoe UI", "Microsoft YaHei", sans-serif;
  }
  * { box-sizing: border-box; }
  html, body { margin: 0; padding: 0; color: var(--foreground); font-family: var(--font-sans); }
  .shell { width: 100%; max-width: 1120px; margin: 0 auto; display: flex; flex-direction: column; gap: 10px; }
  .viewport {
    position: relative; width: 100%; height: 344px;
    border-radius: var(--radius); overflow: hidden; background: #05070b; border: 1px solid var(--border);
  }
  #glCanvas { width: 100%; height: 100%; display: block; cursor: grab; }
  #glCanvas:active { cursor: grabbing; }
  .vignette { position: absolute; inset: 0; pointer-events: none; background: radial-gradient(ellipse at center, transparent 54%, rgba(0,0,0,0.62) 100%); }
  .hud-top, .hud-bot {
    position: absolute; left: 10px; right: 10px; display: flex; justify-content: space-between; align-items: center;
    gap: 8px; flex-wrap: wrap; pointer-events: none;
  }
  .hud-top { top: 10px; }
  .hud-bot { bottom: 8px; font-family: var(--font-mono); font-size: 11px; color: rgba(226,232,240,0.82); }
  .pill {
    font-family: var(--font-mono); font-size: 11px; padding: 5px 9px; border-radius: 6px;
    background: rgba(8,10,15,0.80); border: 1px solid rgba(255,255,255,0.14); color: #e2e8f0;
  }
  .pill strong { color: #f87171; }
  .panel {
    background: var(--card); border: 1px solid var(--border); border-radius: var(--radius);
    padding: 12px 14px; display: flex; flex-direction: column; gap: 8px;
  }
  .row { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; }
  .lbl { font-family: var(--font-mono); font-size: 11px; color: var(--muted-foreground); min-width: 62px; }
  button.btn {
    appearance: none; border: 1px solid var(--border); background: var(--secondary); color: var(--foreground);
    font-family: var(--font-sans); font-size: 12px; padding: 5px 10px; border-radius: 7px; cursor: pointer;
  }
  button.btn:hover { border-color: rgba(239,68,68,0.68); }
  button.btn.active { background: var(--primary); border-color: var(--primary); color: #fff; }
  .scrubber { flex: 1; min-width: 150px; accent-color: var(--primary); }
  .chk { display: inline-flex; align-items: center; gap: 5px; font-size: 12px; color: var(--muted-foreground); cursor: pointer; }
  .chk input { accent-color: var(--primary); }
  .grid-2 { display: grid; grid-template-columns: 1.25fr 1fr; gap: 10px; }
  @media (max-width: 700px) { .grid-2 { grid-template-columns: 1fr; } }
  .chart-box {
    background: var(--card); border: 1px solid var(--border); border-radius: var(--radius);
    padding: 12px 14px; display: flex; flex-direction: column; gap: 6px;
  }
  .chart-head { display: flex; justify-content: space-between; align-items: center; font-family: var(--font-mono); font-size: 11px; color: var(--muted-foreground); flex-wrap: wrap; gap: 6px; }
  #bwCanvas { width: 100%; height: 152px; display: block; }
  .kpi-grid { display: grid; grid-template-columns: repeat(2, 1fr); gap: 8px; }
  .kpi {
    background: var(--secondary); border: 1px solid var(--border); border-radius: 8px;
    padding: 8px 10px; display: flex; flex-direction: column; gap: 3px;
  }
  .kpi-k { font-family: var(--font-mono); font-size: 10.5px; color: var(--muted-foreground); }
  .kpi-v { font-family: var(--font-mono); font-size: 14px; font-weight: 700; color: var(--foreground); }
  .kpi-v small { font-size: 10px; font-weight: 400; color: var(--muted-foreground); margin-left: 3px; }
  .kpi-v.accent { color: #f87171; }
  .kpi-v.ok { color: #4ade80; }
  .status { font-family: var(--font-mono); font-size: 11px; color: var(--muted-foreground); display: flex; justify-content: space-between; flex-wrap: wrap; gap: 8px; }
</style>
</head>
<body>
<div class="shell">
  <div class="viewport">
    <canvas id="glCanvas"></canvas>
    <div class="vignette"></div>
    <div class="hud-top">
      <div class="pill" id="beatBanner"><strong>03 // 猩红培养舱过载亮灯</strong></div>
      <div class="pill" id="hudStats">初始化 WebGL...</div>
    </div>
    <div class="hud-bot">
      <span>BIO-VAT SECTOR 09 // CRIMSONVAT · SCP:SL 14.2.9 LabAPI 1.1.7 低带宽三维入场</span>
      <span>Space 播放/暂停 · R 从 0s 重播 · ,/. 逐帧 · 切换 SL 档位可对比实机效果</span>
    </div>
  </div>

  <div class="panel">
    <div class="row">
      <span class="lbl">播放控制</span>
      <button class="btn active" id="playBtn">暂停</button>
      <button class="btn" id="restartBtn">从头重播</button>
      <input class="scrubber" id="scrubber" type="range" min="0" max="1000" value="772" />
      <span class="pill" id="timeLabel">6.95s / 9.0s</span>
      <button class="btn" data-speed="0.5">0.5×</button>
      <button class="btn active" data-speed="1">1.0×</button>
      <button class="btn" data-speed="1.5">1.5×</button>
      <button class="btn" id="muteBtn">静音</button>
      <button class="btn" id="recBtn">录制 9s 视频</button>
    </div>

    <div class="row">
      <span class="lbl">四拍跳转</span>
      <button class="btn" data-beat="0.0">01 防爆闸门 (0.0s)</button>
      <button class="btn" data-beat="2.6">02 天桥无人机 (2.6s)</button>
      <button class="btn" data-beat="5.6">03 猩红过载 (5.6s)</button>
      <button class="btn" data-beat="7.8">04 人形苏醒 (7.8s)</button>
      <span class="lbl" style="margin-left:8px;">视角模式</span>
      <button class="btn active" data-cam="cinematic">第一人称入场</button>
      <button class="btn" data-cam="free">自由巡检视角</button>
    </div>

    <div class="row">
      <span class="lbl">网格档位</span>
      <button class="btn active" data-model="HighDetail">高模合批版 (25 DC)</button>
      <button class="btn" data-model="Lite">SL Lite (232件·推荐)</button>
      <button class="btn" data-model="Standard">SL Standard (282件)</button>
      <button class="btn" data-model="UltraLite">SL UltraLite (137件)</button>
      <span class="lbl" style="margin-left:8px;">检查着色</span>
      <button class="btn active" data-shade="render">猩红实景</button>
      <button class="btn" data-shade="segments">分段流式着色</button>
      <button class="btn" data-shade="wire">线框拓扑</button>
      <label class="chk" style="margin-left:auto;"><input id="streamToggle" type="checkbox" checked />模拟分段加载与闸门回收</label>
    </div>

    <div class="status">
      <span id="statusLine">三段流式同步（橙=Seg0通道闸门 / 青=Seg1桁架天桥泵体 / 红=Seg2培养舱无人机人形）· 与 CrimsonVat.dll 同源 CV02 资产</span>
      <span>虚线=未分段 30Hz (33.4 KB/s 峰值) · 实线=双令牌桶整形</span>
    </div>
  </div>

  <div class="grid-2">
    <div class="chart-box">
      <div class="chart-head">
        <strong>Mirror 实时带宽曲线（C# 实测 · 单客户端 KB/s）</strong>
        <span>虚线 Monolithic 30Hz vs 实线当前 LOD</span>
      </div>
      <canvas id="bwCanvas"></canvas>
    </div>
    <div class="chart-box">
      <div class="chart-head"><strong>实测网络与同步遥测（tests/Full.csproj 输出）</strong></div>
      <div class="kpi-grid" id="kpiRow"></div>
    </div>
  </div>
</div>
<script>window.__CV02_PREVIEW__=${safePreview};window.__CV02_BENCH__=${safeBench};</script>
<script>${jsBundle}</script>
</body>
</html>
`;

fs.mkdirSync(releaseDir, { recursive: true });
const outPath = path.join(releaseDir, 'CrimsonVat.html');
fs.writeFileSync(outPath, html, 'utf8');
console.log(`Built offline ${outPath}: ${(Buffer.byteLength(html, 'utf8') / 1024).toFixed(1)} KB`);
