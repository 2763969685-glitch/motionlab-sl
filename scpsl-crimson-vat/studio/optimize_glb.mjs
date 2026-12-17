// Mesh & Draw-Call Optimizer for SCP:SL Crimson Bio-Vat (BIO-VAT SECTOR 09)
// Batches all static hall/vat/truss/canister/catwalk geometry by material while preserving
// independent animated rig nodes: Entry_Blast_Shutter, Vat_Subject_Core, Drone_Left_Hero, Drone_Right_Hero.

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const studioDir = path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1'));
const projectDir = path.resolve(studioDir, '..');
const tmpModules = path.join(os.tmpdir(), 'scp_sl_bundler', 'node_modules');

const THREE = await import(pathToFileURL(path.join(tmpModules, 'three', 'build', 'three.module.js')).href);
const { mergeGeometries, mergeVertices } = await import(
  pathToFileURL(path.join(tmpModules, 'three', 'examples', 'jsm', 'utils', 'BufferGeometryUtils.js')).href
);
const { GLTFExporter } = await import(
  pathToFileURL(path.join(tmpModules, 'three', 'examples', 'jsm', 'exporters', 'GLTFExporter.js')).href
);
const { buildCrimsonVatScene } = await import(pathToFileURL(path.join(studioDir, 'crimson_vat_scene_builder.mjs')).href);

if (typeof globalThis.FileReader === 'undefined') {
  globalThis.FileReader = class {
    readAsArrayBuffer(blob) {
      blob.arrayBuffer().then((buf) => {
        this.result = buf;
        if (this.onloadend) this.onloadend();
        if (this.onload) this.onload({ target: this });
      });
    }
    readAsDataURL(blob) {
      blob.arrayBuffer().then((buf) => {
        this.result = 'data:application/octet-stream;base64,' + Buffer.from(buf).toString('base64');
        if (this.onloadend) this.onloadend();
        if (this.onload) this.onload({ target: this });
      });
    }
  };
}

function normalizeForMerge(geom) {
  let g = geom.index ? geom.toNonIndexed() : geom.clone();
  if (!g.attributes.normal) g.computeVertexNormals();
  if (!g.attributes.uv) {
    g.setAttribute('uv', new THREE.BufferAttribute(new Float32Array(g.attributes.position.count * 2), 2));
  }
  for (const attr of Object.keys(g.attributes)) {
    if (attr !== 'position' && attr !== 'normal' && attr !== 'uv') g.deleteAttribute(attr);
  }
  const pos = g.attributes.position;
  for (let i = 0; i < pos.count; i++) {
    pos.setXYZ(
      i,
      Math.round(pos.getX(i) * 2000) / 2000,
      Math.round(pos.getY(i) * 2000) / 2000,
      Math.round(pos.getZ(i) * 2000) / 2000
    );
  }
  const nrm = g.attributes.normal;
  const v = new THREE.Vector3();
  for (let i = 0; i < nrm.count; i++) {
    v.fromBufferAttribute(nrm, i);
    if (v.lengthSq() > 1e-10) v.normalize();
    else v.set(0, 1, 0);
    nrm.setXYZ(i, v.x, v.y, v.z);
  }
  return g;
}

function mergeGroupByMaterial(sourceGroup, targetName, invParentMatrix = null) {
  sourceGroup.updateWorldMatrix(true, true);
  const buckets = new Map();

  sourceGroup.traverse((obj) => {
    if (!obj.isMesh || !obj.geometry) return;
    let srcGeom = obj.geometry;
    // Lean tube tessellation during export to cut vertex bloat cleanly
    if (srcGeom.type === 'TubeGeometry' && srcGeom.parameters?.path) {
      const p = srcGeom.parameters;
      srcGeom = new THREE.TubeGeometry(p.path, Math.min(12, p.tubularSegments || 14), p.radius, Math.min(5, p.radialSegments || 6), false);
    }
    const g = normalizeForMerge(srcGeom);
    const mat4 = obj.matrixWorld.clone();
    if (invParentMatrix) mat4.premultiply(invParentMatrix);
    g.applyMatrix4(mat4);

    const mat = Array.isArray(obj.material) ? obj.material[0] : obj.material;
    const key = mat.name || mat.uuid;
    if (!buckets.has(key)) buckets.set(key, { mat, geoms: [] });
    buckets.get(key).geoms.push(g);
  });

  const out = new THREE.Group();
  out.name = targetName;
  for (const [key, { mat, geoms }] of buckets.entries()) {
    const rawMerged = mergeGeometries(geoms, false);
    if (!rawMerged) continue;
    if (!mat.map && !mat.bumpMap && !mat.emissiveMap && rawMerged.attributes.uv) {
      rawMerged.deleteAttribute('uv');
    }
    const merged = mergeVertices(rawMerged, 1e-3);
    rawMerged.dispose();
    merged.computeBoundingSphere();
    const mesh = new THREE.Mesh(merged, mat);
    mesh.name = `${targetName}_${key}`;
    mesh.castShadow = !key.includes('Glass') && !key.includes('Fluid');
    mesh.receiveShadow = true;
    out.add(mesh);
    geoms.forEach((g) => g.dispose());
  }
  return out;
}

function measureScene(scene) {
  let meshes = 0;
  let tris = 0;
  let verts = 0;
  scene.traverse((o) => {
    if (o.isMesh && o.geometry) {
      meshes++;
      const g = o.geometry;
      verts += g.attributes.position.count;
      tris += g.index ? g.index.count / 3 : g.attributes.position.count / 3;
    }
  });
  return { meshes, tris: Math.round(tris), verts };
}

async function exportGlb(scene) {
  const exporter = new GLTFExporter();
  return new Promise((resolve, reject) => {
    exporter.parse(scene, (res) => resolve(Buffer.from(res)), reject, { binary: true });
  });
}

const raw = buildCrimsonVatScene(THREE);
if (raw.rig.lights.hemi?.parent) raw.rig.lights.hemi.parent.remove(raw.rig.lights.hemi);
// Remove Points particle cloud from raw GLB comparison (or keep mesh-only clean glTF)
const rawParticles = raw.scene.getObjectByName('Chamber_Embers_Mist');
if (rawParticles?.parent) rawParticles.parent.remove(rawParticles);

const rawStats = measureScene(raw.scene);
const rawGlbBytes = (await exportGlb(raw.scene)).length;

raw.scene.updateWorldMatrix(true, true);
const shutter = raw.rig.shutter;
const subject = raw.rig.subjectCore;
const droneL = raw.rig.droneLeft;
const droneR = raw.rig.droneRight;
const lightsGrp = raw.scene.getObjectByName('Lighting_Rig');

const optShutter = mergeGroupByMaterial(shutter, 'Entry_Blast_Shutter', shutter.matrixWorld.clone().invert());
const shutterWorldPos = new THREE.Vector3();
const shutterWorldQuat = new THREE.Quaternion();
shutter.getWorldPosition(shutterWorldPos);
shutter.getWorldQuaternion(shutterWorldQuat);
optShutter.position.copy(shutterWorldPos);
optShutter.quaternion.copy(shutterWorldQuat);

const optSubject = mergeGroupByMaterial(subject, 'Vat_Subject_Core', subject.matrixWorld.clone().invert());
optSubject.position.copy(subject.position);

const optDroneL = mergeGroupByMaterial(droneL, 'Drone_Left_Hero', droneL.matrixWorld.clone().invert());
optDroneL.position.copy(droneL.position);
optDroneL.quaternion.copy(droneL.quaternion);

const optDroneR = mergeGroupByMaterial(droneR, 'Drone_Right_Hero', droneR.matrixWorld.clone().invert());
optDroneR.position.copy(droneR.position);
optDroneR.quaternion.copy(droneR.quaternion);

shutter.parent.remove(shutter);
subject.parent.remove(subject);
droneL.parent.remove(droneL);
droneR.parent.remove(droneR);

const optStatic = mergeGroupByMaterial(raw.scene, 'Well_Static_Batched');

const optScene = new THREE.Scene();
optScene.name = 'SCP_SL_Crimson_BioVat_Optimized';
optScene.add(optStatic, optShutter, optSubject, optDroneL, optDroneR);
if (lightsGrp) optScene.add(lightsGrp);

const optStats = measureScene(optScene);
const optGlbBuf = await exportGlb(optScene);

const releaseDir = path.join(projectDir, 'release');
fs.mkdirSync(releaseDir, { recursive: true });
const optGlbPath = path.join(releaseDir, 'crimson_vat_opt.glb');
fs.writeFileSync(optGlbPath, optGlbBuf);

const report = {
  before: { meshes: rawStats.meshes, triangles: rawStats.tris, vertices: rawStats.verts, glbBytes: rawGlbBytes },
  after: { meshes: optStats.meshes, triangles: optStats.tris, vertices: optStats.verts, glbBytes: optGlbBuf.length },
  reductionPct: {
    drawCalls: Number(((1 - optStats.meshes / rawStats.meshes) * 100).toFixed(1)),
    triangles: Number(((1 - optStats.tris / rawStats.tris) * 100).toFixed(1)),
    glbBytes: Number(((1 - optGlbBuf.length / rawGlbBytes) * 100).toFixed(1)),
  },
};
fs.writeFileSync(path.join(studioDir, 'mesh_optimization_report.json'), JSON.stringify(report, null, 2));

console.log('=== CrimsonVat GLB Mesh & Draw-Call Optimization ===');
console.log(`Draw Calls (Meshes): ${rawStats.meshes} -> ${optStats.meshes} (-${report.reductionPct.drawCalls}%)`);
console.log(`Triangles          : ${rawStats.tris} -> ${optStats.tris} (-${report.reductionPct.triangles}%)`);
console.log(`GLB Size           : ${(rawGlbBytes / 1024).toFixed(1)} KB -> ${(optGlbBuf.length / 1024).toFixed(1)} KB (-${report.reductionPct.glbBytes}%)`);
console.log(`Wrote ${optGlbPath}`);
