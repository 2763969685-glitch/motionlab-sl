// High-Detail Three.js 3D Scene Builder: SCP:SL Crimson Bio-Vat (BIO-VAT SECTOR 09)
// Faithful to Dongjun_art / TZ Blender 4-image reference (concept + render + clay + wireframe).
// Single source of truth for HighDetail preview mode and GLB static-batching optimizer.

export const VAT_CAMERA_PRESETS = {
  hero_concept: {
    label: '原图仰拍主视角',
    pos: [-7.25, 4.18, 11.45],
    target: [0.55, 6.28, 0.0],
    fov: 52,
  },
  tunnel_entry: {
    label: '通道闸门起点 (0s)',
    pos: [-10.1, 4.18, 14.85],
    target: [-1.8, 5.25, 3.2],
    fov: 52,
  },
  vat_closeup: {
    label: '猩红培养舱特写',
    pos: [-2.1, 6.6, 5.8],
    target: [0.0, 6.55, 0.0],
    fov: 42,
  },
  overview_iso: {
    label: '深井全室巡检',
    pos: [-10.8, 11.5, 11.2],
    target: [0.0, 5.4, 0.5],
    fov: 52,
  },
};

function makeCanvas(w, h) {
  if (typeof document === 'undefined') return null;
  const c = document.createElement('canvas');
  c.width = w;
  c.height = h;
  return c;
}

function createVatTextures(THREE) {
  const tex = {};
  if (typeof document === 'undefined') return tex;

  // 1. Dark Ribbed Industrial Steel Wall (vertical flutes + subtle rust/grime)
  {
    const c = makeCanvas(512, 512);
    const ctx = c.getContext('2d');
    ctx.fillStyle = '#25282e';
    ctx.fillRect(0, 0, 512, 512);
    for (let x = 0; x < 512; x += 16) {
      ctx.fillStyle = '#333840';
      ctx.fillRect(x, 0, 7, 512);
      ctx.fillStyle = '#15181d';
      ctx.fillRect(x + 7, 0, 5, 512);
    }
    // Horizontal seam plates + grime bands
    ctx.fillStyle = 'rgba(10,12,15,0.55)';
    for (let y = 0; y < 512; y += 128) ctx.fillRect(0, y, 512, 8);
    for (let i = 0; i < 1600; i++) {
      ctx.fillStyle = Math.random() > 0.5 ? 'rgba(90,35,35,0.06)' : 'rgba(200,210,220,0.03)';
      ctx.fillRect(Math.random() * 512, Math.random() * 512, 6, 18);
    }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping;
    t.repeat.set(8, 3);
    t.colorSpace = THREE.SRGBColorSpace;
    tex.wallRib = t;
  }

  // 2. Riveted Gunmetal / Maroon Armor Plate
  {
    const c = makeCanvas(256, 256);
    const ctx = c.getContext('2d');
    ctx.fillStyle = '#483438';
    ctx.fillRect(0, 0, 256, 256);
    ctx.strokeStyle = '#1e1618';
    ctx.lineWidth = 4;
    ctx.strokeRect(4, 4, 248, 248);
    ctx.fillStyle = '#735b60';
    for (const x of [18, 128, 238]) {
      for (const y of [18, 128, 238]) {
        ctx.beginPath();
        ctx.arc(x, y, 4, 0, Math.PI * 2);
        ctx.fill();
      }
    }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping;
    t.colorSpace = THREE.SRGBColorSpace;
    tex.armorPlate = t;
  }

  // 3. Industrial Hazard Stripe (for Entry Blast Shutter)
  {
    const c = makeCanvas(256, 128);
    const ctx = c.getContext('2d');
    ctx.fillStyle = '#c88c14';
    ctx.fillRect(0, 0, 256, 128);
    ctx.fillStyle = '#14161a';
    for (let x = -128; x < 384; x += 36) {
      ctx.beginPath();
      ctx.moveTo(x, 0); ctx.lineTo(x + 18, 0);
      ctx.lineTo(x - 46, 128); ctx.lineTo(x - 64, 128);
      ctx.closePath(); ctx.fill();
    }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping;
    t.colorSpace = THREE.SRGBColorSpace;
    tex.hazard = t;
  }

  return tex;
}

function createVatMaterials(THREE, tex) {
  return {
    wallSteel: new THREE.MeshStandardMaterial({
      name: 'M_Well_RibbedSteel',
      color: 0x555d68,
      map: tex.wallRib || null,
      metalness: 0.55,
      roughness: 0.54,
    }),
    trussSteel: new THREE.MeshStandardMaterial({
      name: 'M_Truss_DarkIron',
      color: 0x424854,
      metalness: 0.66,
      roughness: 0.44,
    }),
    maroonArmor: new THREE.MeshStandardMaterial({
      name: 'M_Vat_MaroonArmor',
      color: 0x6b4349,
      map: tex.armorPlate || null,
      metalness: 0.54,
      roughness: 0.42,
    }),
    gunmetal: new THREE.MeshStandardMaterial({
      name: 'M_Vat_Gunmetal',
      color: 0x2c3038,
      metalness: 0.74,
      roughness: 0.34,
    }),
    brightSteel: new THREE.MeshStandardMaterial({
      name: 'M_Vat_PolishedSteel',
      color: 0x9aa3ad,
      metalness: 0.80,
      roughness: 0.28,
    }),
    cableDark: new THREE.MeshStandardMaterial({
      name: 'M_Cable_Charcoal',
      color: 0x1e2128,
      metalness: 0.35,
      roughness: 0.58,
    }),
    veinCrimson: new THREE.MeshStandardMaterial({
      name: 'M_BioVein_Crimson',
      color: 0x7c1218,
      emissive: 0x3b0408,
      emissiveIntensity: 0.45,
      metalness: 0.22,
      roughness: 0.38,
    }),
    vatGlass: new THREE.MeshStandardMaterial({
      name: 'M_Vat_CrimsonGlass',
      color: 0xb50912,
      emissive: 0x6b0409,
      emissiveIntensity: 0.68,
      metalness: 0.14,
      roughness: 0.10,
      transparent: true,
      opacity: 0.48,
      depthWrite: false,
      side: THREE.DoubleSide,
    }),
    canisterGlass: new THREE.MeshStandardMaterial({
      name: 'M_Canister_CrimsonFluid',
      color: 0xb80810,
      emissive: 0x9e060e,
      emissiveIntensity: 1.15,
      metalness: 0.12,
      roughness: 0.18,
    }),
    subjectGlow: new THREE.MeshStandardMaterial({
      name: 'M_Subject_Silhouette',
      color: 0xd92622,
      emissive: 0xb81014,
      emissiveIntensity: 0.95,
      metalness: 0.15,
      roughness: 0.48,
    }),
    subjectHeart: new THREE.MeshStandardMaterial({
      name: 'M_Subject_CoreNode',
      color: 0xff9a8a,
      emissive: 0xe61c1c,
      emissiveIntensity: 2.0,
      roughness: 0.2,
    }),
    eyeRed: new THREE.MeshStandardMaterial({
      name: 'M_Drone_EyeRed',
      color: 0xff4444,
      emissive: 0xef1016,
      emissiveIntensity: 2.2,
      roughness: 0.18,
    }),
    bladeRed: new THREE.MeshStandardMaterial({
      name: 'M_Watcher_RedBlade',
      color: 0xff4848,
      emissive: 0xef1016,
      emissiveIntensity: 2.5,
      roughness: 0.16,
    }),
    watcherCloak: new THREE.MeshStandardMaterial({
      name: 'M_Watcher_Cloak',
      color: 0x2c3038,
      metalness: 0.12,
      roughness: 0.84,
    }),
    watcherArmor: new THREE.MeshStandardMaterial({
      name: 'M_Watcher_SilverArmor',
      color: 0x9aa3ad,
      metalness: 0.85,
      roughness: 0.24,
    }),
    coldLamp: new THREE.MeshStandardMaterial({
      name: 'M_Tunnel_ColdLamp',
      color: 0xe6f2ff,
      emissive: 0xcbe4ff,
      emissiveIntensity: 2.5,
      roughness: 0.2,
    }),
    hazard: new THREE.MeshStandardMaterial({
      name: 'M_Shutter_Hazard',
      color: 0xffffff,
      map: tex.hazard || null,
      metalness: 0.2,
      roughness: 0.5,
    }),
  };
}

function addBox(THREE, parent, w, h, d, x, y, z, mat, name = '') {
  const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
  m.position.set(x, y, z);
  m.castShadow = true;
  m.receiveShadow = true;
  if (name) m.name = name;
  parent.add(m);
  return m;
}

function addCyl(THREE, parent, rt, rb, h, seg, x, y, z, mat, name = '') {
  const m = new THREE.Mesh(new THREE.CylinderGeometry(rt, rb, h, seg), mat);
  m.position.set(x, y, z);
  m.castShadow = true;
  m.receiveShadow = true;
  if (name) m.name = name;
  parent.add(m);
  return m;
}

function addTube(THREE, parent, pts, radius, mat, name = '', tSeg = 22, rSeg = 7) {
  const vecs = pts.map(([x, y, z]) => new THREE.Vector3(x, y, z));
  const curve = new THREE.CatmullRomCurve3(vecs);
  const m = new THREE.Mesh(new THREE.TubeGeometry(curve, tSeg, radius, rSeg, false), mat);
  m.castShadow = true;
  m.receiveShadow = true;
  if (name) m.name = name;
  parent.add(m);
  return m;
}

// 1. Cylindrical Industrial Mega-Well with 12 X-Braced Steel Trusses & Ring Decks
function buildCylindricalHall(THREE, mat) {
  const group = new THREE.Group();
  group.name = 'Cylindrical_Hall';

  const R = 15.6;
  const H = 16.0;

  // Outer faceted cylindrical shell with a clean doorway cutout at the catwalk tunnel (-8.75, 12.85)!
  // Three.js CylinderGeometry theta=0 is +Z, increasing toward +X; tunnel is at (-8.75, +12.85) -> theta = -0.60 rad.
  const gapHalf = 0.14;
  const wallGeom = new THREE.CylinderGeometry(R, R, H, 24, 1, true, -0.60 + gapHalf, Math.PI * 2 - gapHalf * 2);
  wallGeom.scale(-1, 1, 1); // flip normals inward
  // Because scale(-1,1,1) mirrors X, negate thetaStart by using rotation.y = 0 on mirrored angle -> instead use DoubleSide without X mirror!
  const wallGeomClean = new THREE.CylinderGeometry(R, R, H, 24, 1, true, -0.60 + gapHalf, Math.PI * 2 - gapHalf * 2);
  const wallMatInward = mat.wallSteel.clone();
  wallMatInward.side = THREE.BackSide;
  const wall = new THREE.Mesh(wallGeomClean, wallMatInward);
  wall.position.y = H / 2;
  wall.receiveShadow = true;
  wall.name = 'Well_CylinderWall';
  group.add(wall);
  // Upper lintel arc sealing above the tunnel doorway (y = 6.2 to 16.0)
  const lintelGeom = new THREE.CylinderGeometry(R, R, H - 6.2, 4, 1, true, -0.60 - gapHalf, gapHalf * 2);
  const lintel = new THREE.Mesh(lintelGeom, wallMatInward);
  lintel.position.y = 6.2 + (H - 6.2) / 2;
  lintel.name = 'Well_DoorwayLintel';
  group.add(lintel);
  void wallGeom;

  // Dark abyss floor & ceiling cap
  const floor = new THREE.Mesh(new THREE.CylinderGeometry(R + 0.5, R + 0.5, 0.3, 24), mat.gunmetal);
  floor.position.y = -0.15;
  floor.receiveShadow = true;
  floor.name = 'Well_Floor';
  group.add(floor);

  const ceil = new THREE.Mesh(new THREE.CylinderGeometry(R + 0.5, R + 0.5, 0.4, 24), mat.cableDark);
  ceil.position.y = H + 0.2;
  ceil.name = 'Well_Ceiling';
  group.add(ceil);

  // 3 Horizontal Ring Girder Decks around perimeter (y = 2.6, 8.6, 12.8)
  for (const ry of [2.6, 8.6, 12.8]) {
    const ring = new THREE.Mesh(new THREE.TorusGeometry(R - 0.55, 0.22, 8, 32), mat.trussSteel);
    ring.rotation.x = Math.PI / 2;
    ring.position.y = ry;
    ring.name = `Well_RingGirder_${ry}`;
    group.add(ring);
  }

  // 12 Vertical Lattice Truss Columns with Cross X-Bracing (skip doorway sector around angle ~2.17 rad!)
  const trussCount = 12;
  for (let i = 0; i < trussCount; i++) {
    const a = (i / trussCount) * Math.PI * 2 + 0.14;
    if (Math.abs(a - 2.17) < 0.28) continue; // Keep catwalk tunnel doorway 100% unobstructed!
    const col = new THREE.Group();
    col.name = `Well_TrussCol_${i}`;
    col.position.set(Math.cos(a) * (R - 0.72), 0, Math.sin(a) * (R - 0.72));
    col.rotation.y = -a + Math.PI / 2;

    // Two vertical rails per truss tower
    addBox(THREE, col, 0.14, H, 0.18, -0.52, H / 2, 0, mat.trussSteel, 'Truss_RailL');
    addBox(THREE, col, 0.14, H, 0.18, 0.52, H / 2, 0, mat.trussSteel, 'Truss_RailR');
    // Cross X-bracing bays every 2.0m
    for (let y = 1.0; y < H - 1.0; y += 2.0) {
      addBox(THREE, col, 1.04, 0.08, 0.1, 0, y, 0, mat.trussSteel, 'Truss_Rung');
      const d1 = addBox(THREE, col, 1.48, 0.06, 0.08, 0, y + 1.0, 0, mat.trussSteel, 'Truss_Diag1');
      d1.rotation.z = 0.85;
      const d2 = addBox(THREE, col, 1.48, 0.06, 0.08, 0, y + 1.0, 0, mat.trussSteel, 'Truss_Diag2');
      d2.rotation.z = -0.85;
    }
    group.add(col);
  }

  // Background Wall-Perched Spider Drone Swarm (tiny dark silhouettes + clusters of glowing red eyes!)
  const swarmAngles = [-2.55, -2.25, -1.95, -1.62, -1.25, -0.85, -0.45, -0.05, 0.35, 0.72, 2.45, 2.85];
  swarmAngles.forEach((ang, idx) => {
    const y = 7.4 + (idx % 4) * 1.45;
    const r = R - 1.35;
    const d = new THREE.Group();
    d.name = `WallSwarm_Drone_${idx}`;
    d.position.set(Math.cos(ang) * r, y, Math.sin(ang) * r);
    d.lookAt(0, 6.2, 0);
    addBox(THREE, d, 0.52, 0.32, 0.44, 0, 0, 0, mat.gunmetal, 'Swarm_Body');
    for (const sx of [-0.36, 0.36]) {
      const leg = addBox(THREE, d, 0.55, 0.07, 0.08, sx, -0.08, 0.12, mat.maroonArmor, 'Swarm_Leg');
      leg.rotation.z = sx > 0 ? -0.65 : 0.65;
    }
    // Red sensor eye cluster piercing the darkness!
    for (const ex of [-0.09, 0.0, 0.09]) {
      const eye = new THREE.Mesh(new THREE.SphereGeometry(0.05, 6, 6), mat.eyeRed);
      eye.position.set(ex, 0.02, 0.24);
      d.add(eye);
    }
    group.add(d);
  });

  // Elevated Steel Catwalk Bridge (Lower-Left Foreground -> Central Vat Base)
  const catwalk = new THREE.Group();
  catwalk.name = 'Catwalk_Bridge';
  const cwStart = new THREE.Vector3(-8.95, 2.65, 12.95);
  const cwEnd = new THREE.Vector3(0.4, 2.65, 4.35);
  const cwDir = cwEnd.clone().sub(cwStart);
  const cwLen = cwDir.length();
  const cwMid = cwStart.clone().add(cwEnd).multiplyScalar(0.5);
  const cwYaw = Math.atan2(cwDir.x, cwDir.z);

  catwalk.position.copy(cwMid);
  catwalk.rotation.y = cwYaw;
  addBox(THREE, catwalk, 1.85, 0.16, cwLen, 0, 0, 0, mat.gunmetal, 'Catwalk_Deck');
  // Side steel I-beams & safety handrails
  for (const sx of [-0.9, 0.9]) {
    addBox(THREE, catwalk, 0.1, 0.28, cwLen, sx, -0.08, 0, mat.trussSteel, 'Catwalk_SideBeam');
    addBox(THREE, catwalk, 0.06, 0.06, cwLen, sx, 1.05, 0, mat.trussSteel, 'Catwalk_TopRail');
    addBox(THREE, catwalk, 0.045, 0.045, cwLen, sx, 0.56, 0, mat.trussSteel, 'Catwalk_MidRail');
    for (let z = -cwLen / 2 + 0.4; z <= cwLen / 2 - 0.3; z += 1.45) {
      addBox(THREE, catwalk, 0.055, 1.06, 0.055, sx, 0.54, z, mat.trussSteel, 'Catwalk_Post');
    }
  }
  // Support pillars down to dark well floor
  for (let z = -cwLen / 2 + 1.0; z <= cwLen / 2 - 0.8; z += 2.8) {
    addCyl(THREE, catwalk, 0.11, 0.13, 2.75, 10, -0.78, -1.42, z, mat.trussSteel, 'Catwalk_PillarL');
    addCyl(THREE, catwalk, 0.11, 0.13, 2.75, 10, 0.78, -1.42, z, mat.trussSteel, 'Catwalk_PillarR');
  }
  group.add(catwalk);

  // Industrial Junction Cabinets near catwalk & right base
  addBox(THREE, group, 1.15, 1.45, 0.92, -3.55, 3.25, 4.95, mat.maroonArmor, 'Cabinet_CatwalkShoulder');
  addBox(THREE, group, 1.1, 1.35, 0.95, 4.75, 2.35, 2.85, mat.trussSteel, 'Cabinet_RightBase');

  // Foreground Left Twin-Cylinder Mechanical Rig (exact lower-left anchor in images 1-3!)
  const fgRig = new THREE.Group();
  fgRig.name = 'Foreground_Left_MechRig';
  fgRig.position.set(-7.85, 2.68, 9.65);
  fgRig.rotation.y = 0.58;
  for (const gx of [-0.36, 0.32]) {
    addCyl(THREE, fgRig, 0.28, 0.3, 1.25, 14, gx, 0.58, 0, mat.maroonArmor, 'FgRig_Tank');
    addCyl(THREE, fgRig, 0.31, 0.31, 0.14, 14, gx, 1.15, 0, mat.gunmetal, 'FgRig_CapTop');
    addCyl(THREE, fgRig, 0.31, 0.31, 0.14, 14, gx, 0.08, 0, mat.gunmetal, 'FgRig_CapBot');
  }
  const wheel = new THREE.Mesh(new THREE.TorusGeometry(0.42, 0.075, 8, 18), mat.gunmetal);
  wheel.position.set(0.55, -0.15, 0.32);
  wheel.rotation.y = 0.45;
  fgRig.add(wheel);
  group.add(fgRig);

  // Cloaked Hooded Watcher standing on left third of catwalk (framing vat cleanly!)
  const watcher = new THREE.Group();
  watcher.name = 'Cloaked_Watcher';
  watcher.position.set(-5.35, 2.74, 7.85);
  watcher.rotation.y = 2.32;
  // Armored legs
  for (const sx of [-0.11, 0.11]) {
    addCyl(THREE, watcher, 0.075, 0.06, 0.86, 10, sx, 0.44, 0, mat.watcherArmor, 'Watcher_Leg');
  }
  // Armored torso + shoulder pauldrons
  addCyl(THREE, watcher, 0.21, 0.16, 0.58, 12, 0, 1.15, 0, mat.watcherArmor, 'Watcher_Torso');
  // Flowing hooded cloak/cape behind shoulders
  const cloakGeom = new THREE.CylinderGeometry(0.2, 0.46, 1.38, 12, 1, true, Math.PI * 0.55, Math.PI * 0.9);
  const cloak = new THREE.Mesh(cloakGeom, mat.watcherCloak);
  cloak.position.set(0, 0.82, -0.06);
  cloak.name = 'Watcher_Cloak';
  watcher.add(cloak);
  // Sculpted hood
  const hood = new THREE.Mesh(new THREE.SphereGeometry(0.16, 12, 10), mat.watcherCloak);
  hood.scale.set(0.95, 1.12, 1.1);
  hood.position.set(0, 1.56, 0.02);
  watcher.add(hood);
  // Right arm holding thin crimson energy blade pointing down-right
  const blade = addCyl(THREE, watcher, 0.014, 0.018, 1.25, 8, -0.34, 0.62, 0.16, mat.bladeRed, 'Watcher_CrimsonBlade');
  blade.rotation.z = 0.32;
  blade.rotation.x = 0.18;
  group.add(watcher);

  // Catwalk Access Entry Tunnel + Vertical Blast Shutter flush with R=15.6m wall opening!
  const tunnelGroup = new THREE.Group();
  tunnelGroup.name = 'Entry_Access_Tunnel';
  tunnelGroup.position.set(-8.75, 2.65, 12.85);
  tunnelGroup.rotation.y = -0.60; // aligned directly along catwalk axis toward central vat!

  const tW = 3.4;
  const tH = 3.55;
  const tL = 4.4;
  addBox(THREE, tunnelGroup, tW + 0.5, 0.22, tL, 0, -0.11, tL / 2, mat.gunmetal, 'Tunnel_Floor');
  addBox(THREE, tunnelGroup, tW + 0.5, 0.26, tL, 0, tH + 0.13, tL / 2, mat.trussSteel, 'Tunnel_Ceiling');
  addBox(THREE, tunnelGroup, 0.28, tH, tL, -tW / 2 - 0.14, tH / 2, tL / 2, mat.wallSteel, 'Tunnel_WallL');
  addBox(THREE, tunnelGroup, 0.28, tH, tL, tW / 2 + 0.14, tH / 2, tL / 2, mat.wallSteel, 'Tunnel_WallR');
  addBox(THREE, tunnelGroup, tW + 0.5, tH, 0.28, 0, tH / 2, tL + 0.14, mat.gunmetal, 'Tunnel_RearCap');
  // Heavy bulkhead archway frame around blast shutter
  addBox(THREE, tunnelGroup, 0.32, tH + 0.2, 0.52, -tW / 2 + 0.08, tH / 2, 0.05, mat.gunmetal, 'ShutterFrame_L');
  addBox(THREE, tunnelGroup, 0.32, tH + 0.2, 0.52, tW / 2 - 0.08, tH / 2, 0.05, mat.gunmetal, 'ShutterFrame_R');
  addBox(THREE, tunnelGroup, tW + 0.4, 0.38, 0.56, 0, tH + 0.06, 0.05, mat.gunmetal, 'ShutterFrame_Top');
  addBox(THREE, tunnelGroup, 1.5, 0.08, 0.26, 0, tH - 0.04, 2.0, mat.coldLamp, 'Tunnel_OverheadLamp');
  addBox(THREE, tunnelGroup, 0.65, 0.12, 0.14, 0, tH - 0.22, 0.36, mat.eyeRed, 'Tunnel_StatusBeacon');

  // Vertical Armored Blast Shutter Leaf (rigged to slide UP by +3.45m during Beat 1!)
  const shutter = new THREE.Group();
  shutter.name = 'Entry_Blast_Shutter';
  shutter.position.set(0, 0, 0.05);
  addBox(THREE, shutter, tW - 0.18, tH - 0.06, 0.22, 0, tH / 2, 0, mat.maroonArmor, 'Shutter_Slab');
  addBox(THREE, shutter, tW - 0.32, 0.28, 0.28, 0, 1.55, 0, mat.hazard, 'Shutter_HazardBand');
  addBox(THREE, shutter, tW - 0.5, 0.95, 0.28, 0, 2.65, 0, mat.trussSteel, 'Shutter_UpperArmor');
  addBox(THREE, shutter, tW - 0.5, 0.85, 0.28, 0, 0.65, 0, mat.trussSteel, 'Shutter_LowerArmor');
  tunnelGroup.add(shutter);

  group.add(tunnelGroup);
  return { group, tunnelGroup, shutter };
}

// 2. Hero Central Faceted Crimson Bio-Vat + 4 Angled Hydraulic Pumps + 6 Hanging Canisters
function buildCentralBioVat(THREE, mat) {
  const group = new THREE.Group();
  group.name = 'Central_BioVat';

  // A. Heavy Tiered Circular Reactor Base Pedestal (y = 0 to 3.5m)
  addCyl(THREE, group, 4.35, 4.85, 1.45, 16, 0, 0.72, 0, mat.gunmetal, 'VatBase_LowerTier');
  addCyl(THREE, group, 3.35, 4.15, 0.95, 16, 0, 1.92, 0, mat.maroonArmor, 'VatBase_MidCone');
  addCyl(THREE, group, 2.15, 2.85, 0.85, 16, 0, 2.82, 0, mat.gunmetal, 'VatBase_UpperHub');
  addCyl(THREE, group, 1.72, 1.92, 0.48, 12, 0, 3.45, 0, mat.brightSteel, 'VatBase_CollarRing');

  // Curved walkway railing around vat base
  const baseRail = new THREE.Mesh(new THREE.TorusGeometry(4.15, 0.055, 8, 28, Math.PI * 1.15), mat.trussSteel);
  baseRail.rotation.x = Math.PI / 2;
  baseRail.rotation.z = -0.35;
  baseRail.position.y = 2.65;
  baseRail.name = 'VatBase_SafetyRail';
  group.add(baseRail);

  // Heavy radial floor power conduits sweeping down pedestal into dark abyss
  for (let i = 0; i < 8; i++) {
    const a = (i / 8) * Math.PI * 2 + 0.22;
    const pts = [
      [Math.cos(a) * 1.65, 3.35, Math.sin(a) * 1.65],
      [Math.cos(a) * 2.85, 2.35, Math.sin(a) * 2.85],
      [Math.cos(a) * 4.45, 1.05, Math.sin(a) * 4.45],
      [Math.cos(a) * 5.65, 0.15, Math.sin(a) * 5.65],
    ];
    addTube(THREE, group, pts, 0.13, mat.cableDark, `VatBase_Cable_${i}`, 18, 7);
  }

  // B. 4 Massive Angled Hydraulic Pump Barrels with Coiled Blood-Red Bio-Veins!
  const pumpCollar = new THREE.Mesh(new THREE.TorusGeometry(2.38, 0.14, 10, 24), mat.gunmetal);
  pumpCollar.rotation.x = Math.PI / 2;
  pumpCollar.position.y = 4.35;
  pumpCollar.name = 'Vat_PumpCollarRing';
  group.add(pumpCollar);

  const pumpAngles = [0.68, 2.46, 3.82, 5.6]; // front-right, front-left, rear-left, rear-right
  pumpAngles.forEach((a, idx) => {
    const pg = new THREE.Group();
    pg.name = `Vat_HydraulicPump_${idx}`;
    pg.position.set(Math.cos(a) * 2.15, 4.35, Math.sin(a) * 2.15);
    pg.rotation.y = -a + Math.PI / 2;

    const arm = new THREE.Group();
    arm.rotation.x = 1.08; // tilted dramatically outward & downward!
    addCyl(THREE, arm, 0.44, 0.56, 2.25, 12, 0, 1.05, 0, mat.maroonArmor, 'Pump_Barrel');
    addCyl(THREE, arm, 0.52, 0.52, 0.22, 12, 0, 0.35, 0, mat.gunmetal, 'Pump_Band1');
    addCyl(THREE, arm, 0.58, 0.58, 0.22, 12, 0, 1.55, 0, mat.gunmetal, 'Pump_Band2');
    addCyl(THREE, arm, 0.36, 0.44, 0.36, 12, 0, 2.22, 0, mat.brightSteel, 'Pump_Nozzle');

    // Coiled blood-red bio-vascular hoses wrapping tightly around pump barrel!
    const vPts = [];
    for (let s = 0; s <= 10; s++) {
      const t = s / 10;
      const va = t * Math.PI * 3.4;
      const vr = 0.54 + Math.sin(t * Math.PI) * 0.1;
      vPts.push([Math.cos(va) * vr, 0.3 + t * 1.75, Math.sin(va) * vr]);
    }
    addTube(THREE, arm, vPts, 0.055, mat.veinCrimson, `Pump_BioVein_${idx}`, 22, 6);

    pg.add(arm);
    group.add(pg);
  });

  // C. Towering Faceted Hexagonal Crimson Glass Bio-Vat rotated +30deg so flat glass faces hero camera!
  const vatAngleOffset = Math.PI / 6;
  const vatProfile = [
    new THREE.Vector2(1.42, 3.55),
    new THREE.Vector2(2.65, 8.15), // wide heroic shoulder
    new THREE.Vector2(1.88, 9.75), // tapered neck into top manifold crown
  ];
  const vatGlassGeom = new THREE.LatheGeometry(vatProfile, 6);
  const vatGlass = new THREE.Mesh(vatGlassGeom, mat.vatGlass);
  vatGlass.rotation.y = vatAngleOffset;
  vatGlass.name = 'Vat_CrimsonGlassVessel';
  group.add(vatGlass);

  // Inner bright glowing crimson fluid halo near top shoulder
  const fluidTopCap = addCyl(THREE, group, 1.65, 2.25, 0.52, 6, 0, 9.22, 0, mat.canisterGlass, 'Vat_FluidTopGlow');
  fluidTopCap.rotation.y = vatAngleOffset;
  fluidTopCap.castShadow = false;

  // 6 Heavy Bolted Structural Steel Ribs flanking the 6 prism edges (framing subject cleanly!)
  for (let i = 0; i < 6; i++) {
    const a = (i / 6) * Math.PI * 2 + vatAngleOffset;
    const pts = [
      [Math.cos(a) * 1.48, 3.5, Math.sin(a) * 1.48],
      [Math.cos(a) * 2.74, 8.15, Math.sin(a) * 2.74],
      [Math.cos(a) * 1.96, 9.85, Math.sin(a) * 1.96],
    ];
    addTube(THREE, group, pts, 0.145, mat.gunmetal, `Vat_SteelRib_${i}`, 14, 6);
    const clamp = addBox(THREE, group, 0.34, 0.85, 0.24, Math.cos(a) * 2.68, 8.12, Math.sin(a) * 2.68, mat.maroonArmor, `Vat_RibClamp_${i}`);
    clamp.rotation.y = -a + Math.PI / 2;
  }

  // D. Heavy Top Manifold Crown + Dense Vertical Conduit Core + 6 Suspended Crimson Fluid Canisters!
  addCyl(THREE, group, 2.08, 2.18, 0.85, 12, 0, 10.15, 0, mat.maroonArmor, 'VatCrown_MainRing');
  addCyl(THREE, group, 1.72, 1.95, 0.55, 12, 0, 10.82, 0, mat.gunmetal, 'VatCrown_UpperCap');

  // Vertical bundle of central umbilical pipes climbing into dark upper ceiling
  for (let i = 0; i < 10; i++) {
    const a = (i / 10) * Math.PI * 2;
    const r = 0.45 + (i % 2) * 0.52;
    addCyl(THREE, group, 0.11, 0.11, 5.4, 8, Math.cos(a) * r, 13.4, Math.sin(a) * r, i % 3 === 0 ? mat.brightSteel : mat.cableDark, `VatCrown_CorePipe_${i}`);
  }

  // 6 Suspended Crimson Cylindrical Fluid Canisters on Radial Feeder Spokes (exact placement from images 1-3!)
  const canisters = [
    { x: -3.95, y: 10.65, z: 2.35, r: 0.48, h: 1.55 },
    { x: -2.95, y: 9.25, z: 3.15, r: 0.52, h: 1.75 },
    { x: -5.45, y: 7.45, z: 2.85, r: 0.48, h: 1.65 },
    { x: 2.85, y: 11.45, z: 2.65, r: 0.58, h: 1.95 },
    { x: 2.95, y: 8.65, z: 2.85, r: 0.52, h: 1.72 },
    { x: 5.55, y: 7.75, z: 1.85, r: 0.50, h: 1.68 },
  ];

  canisters.forEach((c, idx) => {
    const cg = new THREE.Group();
    cg.name = `Suspended_Canister_${idx + 1}`;
    cg.position.set(c.x, c.y, c.z);
    // Crimson glass cylinder core + top/bottom heavy dark caps + waist band
    addCyl(THREE, cg, c.r, c.r, c.h, 14, 0, 0, 0, mat.canisterGlass, 'Canister_Fluid');
    addCyl(THREE, cg, c.r * 1.08, c.r * 1.08, 0.24, 14, 0, c.h / 2 + 0.08, 0, mat.gunmetal, 'Canister_CapTop');
    addCyl(THREE, cg, c.r * 1.08, c.r * 1.08, 0.28, 14, 0, -c.h / 2 - 0.1, 0, mat.gunmetal, 'Canister_CapBot');
    addCyl(THREE, cg, c.r * 1.04, c.r * 1.04, 0.14, 14, 0, -c.h * 0.15, 0, mat.gunmetal, 'Canister_MidBand');
    // Vertical suspension cable up to ceiling
    addCyl(THREE, cg, 0.045, 0.045, Math.max(2.0, 16.0 - c.y), 6, 0, (16.0 - c.y) / 2 + c.h / 2, 0, mat.cableDark, 'Canister_SuspendRod');
    group.add(cg);

    // Rigid steel feeder spoke from Vat Crown outward to canister + drooping crimson feed hose
    const ang = Math.atan2(c.z, c.x);
    addTube(THREE, group, [
      [Math.cos(ang) * 1.85, 10.35, Math.sin(ang) * 1.85],
      [c.x * 0.72, Math.max(c.y + 1.15, 10.8), c.z * 0.72],
      [c.x, c.y + c.h / 2 + 0.15, c.z],
    ], 0.085, mat.trussSteel, `Canister_Spoke_${idx + 1}`, 14, 6);
    addTube(THREE, group, [
      [c.x, c.y - c.h / 2 - 0.15, c.z],
      [c.x * 0.78, c.y - c.h / 2 - 0.95, c.z * 0.78],
      [Math.cos(ang) * 2.0, 9.6, Math.sin(ang) * 2.0],
    ], 0.036, mat.veinCrimson, `Canister_RedHose_${idx + 1}`, 14, 5);
  });

  return group;
}

// 3. Suspended Humanoid Subject inside Crimson Bio-Vat (Root 3 — animated breathing/stir!)
function buildVatSubject(THREE, mat) {
  const group = new THREE.Group();
  group.name = 'Vat_Subject_Core';
  group.position.set(0, 6.55, 0);

  // Sculpted humanoid silhouette suspended weightlessly (height ~3.2m inside giant vat)
  // Torso (broad shoulders tapering smoothly to waist/hips)
  const torsoProfile = [
    new THREE.Vector2(0.24, -0.45),
    new THREE.Vector2(0.32, -0.25), // hips
    new THREE.Vector2(0.25, 0.05),  // waist
    new THREE.Vector2(0.39, 0.55),  // chest
    new THREE.Vector2(0.34, 0.74),  // shoulders
    new THREE.Vector2(0.14, 0.85),  // neck
  ];
  const torso = new THREE.Mesh(new THREE.LatheGeometry(torsoProfile, 14), mat.subjectGlow);
  torso.scale.set(1.12, 1.0, 0.62);
  torso.name = 'Subject_Torso';
  group.add(torso);

  // Glowing core heart/chest node visible in Blender render!
  const heart = new THREE.Mesh(new THREE.SphereGeometry(0.11, 10, 8), mat.subjectHeart);
  heart.position.set(0.1, 0.42, 0.22);
  heart.name = 'Subject_HeartNode';
  group.add(heart);

  // Head & neck
  addCyl(THREE, group, 0.11, 0.12, 0.22, 10, 0, 0.92, 0, mat.subjectGlow, 'Subject_Neck');
  const head = new THREE.Mesh(new THREE.SphereGeometry(0.22, 14, 12), mat.subjectGlow);
  head.scale.set(0.86, 1.16, 0.94);
  head.position.set(0, 1.18, 0.02);
  head.name = 'Subject_Head';
  group.add(head);

  // Slightly outstretched floating arms
  for (const sx of [-1, 1]) {
    const upper = addCyl(THREE, group, 0.1, 0.085, 0.68, 10, sx * 0.54, 0.44, 0.02, mat.subjectGlow, `Subject_UpperArm_${sx > 0 ? 'R' : 'L'}`);
    upper.rotation.z = sx * 0.42;
    const fore = addCyl(THREE, group, 0.08, 0.055, 0.64, 10, sx * 0.76, -0.06, 0.06, mat.subjectGlow, `Subject_Forearm_${sx > 0 ? 'R' : 'L'}`);
    fore.rotation.z = sx * 0.24;
  }

  // Weightlessly suspended slightly parted legs
  for (const sx of [-1, 1]) {
    const thigh = addCyl(THREE, group, 0.145, 0.11, 0.85, 10, sx * 0.21, -0.78, 0.02, mat.subjectGlow, `Subject_Thigh_${sx > 0 ? 'R' : 'L'}`);
    thigh.rotation.z = sx * 0.09;
    const shin = addCyl(THREE, group, 0.1, 0.065, 0.84, 10, sx * 0.28, -1.52, -0.04, mat.subjectGlow, `Subject_Shin_${sx > 0 ? 'R' : 'L'}`);
    shin.rotation.z = sx * 0.04;
  }

  return group;
}

// 4. Articulated Multi-Eyed Mechanical Spider-Drone Builder (Roots 1 & 2!)
function buildHeroDrone(THREE, mat, name, pos, yawDeg, scale = 1.0) {
  const g = new THREE.Group();
  g.name = name;
  g.position.set(pos[0], pos[1], pos[2]);
  g.rotation.y = (yawDeg * Math.PI) / 180;
  g.scale.setScalar(scale);

  // Armored core fuselage
  addBox(THREE, g, 0.92, 0.56, 0.96, 0, 0, 0, mat.maroonArmor, 'Drone_Chassis');
  addBox(THREE, g, 0.58, 0.34, 0.52, 0, -0.34, 0.08, mat.gunmetal, 'Drone_UnderPod');
  // Twin side turbine rings
  for (const sx of [-0.62, 0.62]) {
    const ring = new THREE.Mesh(new THREE.TorusGeometry(0.32, 0.08, 8, 16), mat.gunmetal);
    ring.rotation.y = Math.PI / 2;
    ring.position.set(sx, 0.04, -0.05);
    g.add(ring);
  }
  // 4 Articulated Scythe-like Spider Wings/Arms (signature silhouette from images 1 & 2!)
  for (const sx of [-1, 1]) {
    addTube(THREE, g, [
      [sx * 0.55, 0.14, 0.05],
      [sx * 1.25, 0.42, 0.25],
      [sx * 1.85, -0.15, 0.48],
      [sx * 2.15, -0.82, 0.35],
    ], 0.075, mat.maroonArmor, `Drone_ScytheArm_${sx > 0 ? 'R' : 'L'}`, 14, 6);
    addTube(THREE, g, [
      [sx * 0.35, -0.25, 0.1],
      [sx * 0.58, -0.68, 0.25],
      [sx * 0.45, -1.08, 0.12],
    ], 0.05, mat.gunmetal, `Drone_LowerClaw_${sx > 0 ? 'R' : 'L'}`, 10, 5);
  }
  // Cluster of 5 menacing glowing crimson optical eyes!
  const eyeCoords = [[0, 0.02, 0.52], [-0.16, 0.08, 0.5], [0.16, 0.08, 0.5], [-0.11, -0.09, 0.5], [0.11, -0.09, 0.5]];
  eyeCoords.forEach(([ex, ey, ez], i) => {
    const r = i === 0 ? 0.085 : 0.052;
    const eye = new THREE.Mesh(new THREE.SphereGeometry(r, 8, 8), mat.eyeRed);
    eye.position.set(ex, ey, ez);
    eye.name = `Drone_Eye_${i}`;
    g.add(eye);
  });

  return g;
}

function buildVatLightingRig(THREE) {
  const group = new THREE.Group();
  group.name = 'Lighting_Rig';

  const hemi = new THREE.HemisphereLight(0x9fb8d4, 0x2a1014, 1.25);
  hemi.name = 'Light_Hemi_Ambient';
  group.add(hemi);

  // Cool overhead industrial rim light descending down the cylindrical shaft
  const topShaft = new THREE.DirectionalLight(0xd4e6fa, 2.35);
  topShaft.name = 'Light_Shaft_Key';
  topShaft.position.set(-2.5, 15.5, 4.5);
  topShaft.target.position.set(0, 0, -1);
  topShaft.add(topShaft.target);
  topShaft.lookAt(0, 5.5, 0);
  topShaft.castShadow = true;
  topShaft.shadow.mapSize.set(2048, 2048);
  topShaft.shadow.camera.near = 1;
  topShaft.shadow.camera.far = 32;
  topShaft.shadow.camera.left = -14;
  topShaft.shadow.camera.right = 14;
  topShaft.shadow.camera.top = 14;
  topShaft.shadow.camera.bottom = -14;
  group.add(topShaft);

  // Towering Crimson Bio-Vat Internal Core & Front Spill Lights (physically based decay=2!)
  const vatCore = new THREE.PointLight(0xe60e16, 130, 26.0, 2);
  vatCore.name = 'Light_Vat_CrimsonCore';
  vatCore.position.set(0, 6.8, 0.6);
  group.add(vatCore);

  const vatFront = new THREE.PointLight(0xc90a14, 88, 22.0, 2);
  vatFront.name = 'Light_Vat_FrontSpill';
  vatFront.position.set(-2.2, 5.6, 4.8);
  group.add(vatFront);

  const vatTop = new THREE.PointLight(0xe61c18, 68, 20.0, 2);
  vatTop.name = 'Light_Vat_CanisterGlow';
  vatTop.position.set(0.4, 10.6, 2.5);
  group.add(vatTop);

  // Cool silhouette rim lights illuminating cylindrical X-trusses, drones, catwalk & watcher!
  const catwalkRim = new THREE.PointLight(0xadc8e4, 76, 22.0, 2);
  catwalkRim.name = 'Light_Catwalk_Rim';
  catwalkRim.position.set(-7.2, 7.4, 10.6);
  group.add(catwalkRim);

  const wellBackdrop = new THREE.PointLight(0x88a4c2, 110, 32.0, 2);
  wellBackdrop.name = 'Light_Well_BackdropFill';
  wellBackdrop.position.set(2.5, 9.2, -5.5);
  group.add(wellBackdrop);

  // Entry access tunnel overhead lamp (illuminates closed blast shutter in Beat 1!)
  const tunnelLamp = new THREE.PointLight(0xc2dcfa, 28, 11.0, 2);
  tunnelLamp.name = 'Light_Tunnel_Lamp';
  tunnelLamp.position.set(-9.8, 5.4, 14.4);
  group.add(tunnelLamp);

  return {
    group,
    lights: { hemi, topShaft, vatCore, vatFront, vatTop, catwalkRim, wellBackdrop, tunnelLamp },
  };
}

export function buildCrimsonVatScene(THREE) {
  const scene = new THREE.Scene();
  scene.name = 'SCP_SL_Crimson_BioVat';
  scene.background = new THREE.Color(0x07080c);
  scene.fog = new THREE.FogExp2(0x0c0e14, 0.017);

  const textures = createVatTextures(THREE);
  const materials = createVatMaterials(THREE, textures);

  const { group: hallGroup, tunnelGroup, shutter } = buildCylindricalHall(THREE, materials);
  const centralVat = buildCentralBioVat(THREE, materials);
  const subjectCore = buildVatSubject(THREE, materials);
  const droneLeft = buildHeroDrone(THREE, materials, 'Drone_Left_Hero', [-3.85, 7.35, 4.65], 24, 1.0);
  const droneRight = buildHeroDrone(THREE, materials, 'Drone_Right_Hero', [6.35, 5.15, 3.55], -42, 0.92);
  const droneUpper = buildHeroDrone(THREE, materials, 'Drone_Upper_Patrol', [3.55, 8.25, 1.35], -26, 0.56);
  const { group: lightingGroup, lights } = buildVatLightingRig(THREE);

  // Atmospheric rising crimson embers & industrial mist motes inside chamber
  const pCount = 420;
  const pPos = new Float32Array(pCount * 3);
  const pCol = new Float32Array(pCount * 3);
  let seed = 772016;
  const rand = () => {
    seed = (seed * 1664525 + 1013904223) >>> 0;
    return seed / 4294967296;
  };
  for (let i = 0; i < pCount; i++) {
    const a = rand() * Math.PI * 2;
    const r = 1.6 + rand() * 10.5;
    pPos[i * 3] = Math.cos(a) * r;
    pPos[i * 3 + 1] = 1.2 + rand() * 12.2;
    pPos[i * 3 + 2] = Math.sin(a) * r;
    const isRed = rand() > 0.4;
    pCol[i * 3] = isRed ? 1.0 : 0.72;
    pCol[i * 3 + 1] = isRed ? 0.18 : 0.78;
    pCol[i * 3 + 2] = isRed ? 0.16 : 0.85;
  }
  const pGeom = new THREE.BufferGeometry();
  pGeom.setAttribute('position', new THREE.BufferAttribute(pPos, 3));
  pGeom.setAttribute('color', new THREE.BufferAttribute(pCol, 3));
  const particles = new THREE.Points(
    pGeom,
    new THREE.PointsMaterial({
      size: 0.045,
      vertexColors: true,
      transparent: true,
      opacity: 0.65,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
    })
  );
  particles.name = 'Chamber_Embers_Mist';

  scene.add(hallGroup, centralVat, subjectCore, droneLeft, droneRight, droneUpper, particles, lightingGroup);

  let meshCount = 0;
  let triCount = 0;
  scene.traverse((o) => {
    if (o.isMesh && o.geometry) {
      meshCount++;
      const g = o.geometry;
      triCount += g.index ? g.index.count / 3 : g.attributes.position.count / 3;
    }
  });

  const rig = {
    shutter,
    tunnelGroup,
    subjectCore,
    droneLeft,
    droneRight,
    droneUpper,
    particles,
    lights,
    materials,
    setShutterOpen(t) {
      const k = Math.max(0, Math.min(1, t));
      shutter.position.y = k * 3.45;
    },
    setCrimsonSurge(t) {
      const k = Math.max(0, Math.min(1.5, t));
      lights.vatCore.intensity = 120 * k;
      lights.vatFront.intensity = 72 * k;
      lights.vatTop.intensity = 58 * k;
      materials.vatGlass.emissiveIntensity = 0.25 + 0.72 * k;
      materials.canisterGlass.emissiveIntensity = 0.4 + 1.55 * k;
      materials.subjectGlow.emissiveIntensity = 0.35 + 1.35 * k;
    },
    setColdLight(t) {
      const k = Math.max(0, Math.min(1.5, t));
      lights.topShaft.intensity = 2.35 * k;
      lights.catwalkRim.intensity = 76 * k;
      lights.wellBackdrop.intensity = 110 * k;
      lights.hemi.intensity = 1.25 * k;
    },
    updateMotion(tSec) {
      // Gentle zero-G drift & awakening stir of suspended humanoid inside vat
      subjectCore.position.y = 6.55 + Math.sin(tSec * 1.15) * 0.14;
      subjectCore.rotation.y = Math.sin(tSec * 0.42) * 0.18 + (tSec > 7.4 ? (tSec - 7.4) * 0.14 : 0);
      // Left & right hero drones patrol & frame open space flanking the giant vat!
      const u = Math.min(1, Math.max(0, tSec / 9.0));
      droneLeft.position.set(
        -7.4 + u * 1.45 + Math.sin(tSec * 1.3) * 0.22,
        8.45 - u * 0.85 + Math.cos(tSec * 1.7) * 0.18,
        5.8 - u * 0.9
      );
      droneLeft.rotation.y = 0.52 + Math.sin(tSec * 0.7) * 0.16;
      droneLeft.rotation.z = Math.sin(tSec * 1.1) * 0.08;

      droneRight.position.set(
        7.8 - u * 1.65 + Math.cos(tSec * 1.2) * 0.2,
        4.65 + u * 0.65 + Math.sin(tSec * 1.5) * 0.16,
        4.5 - u * 0.85
      );
      droneRight.rotation.y = -0.75 + Math.cos(tSec * 0.8) * 0.16;
      droneRight.rotation.z = -Math.sin(tSec * 1.0) * 0.08;

      particles.rotation.y = tSec * 0.04;
    },
  };

  return {
    scene,
    rig,
    materials,
    stats: { meshCount, triCount: Math.round(triCount) },
    cameraPresets: VAT_CAMERA_PRESETS,
  };
}
