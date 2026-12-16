// Modular SCP:SL Containment Chamber 3D Scene Builder (v2 — High-Detail Modeling)
// Single source of truth for both the interactive Three.js viewer and .glb export.

export const CAMERA_PRESETS = {
  hero_reference: {
    label: '原图主视角 (21:9)',
    pos: [0.0, 1.96, 12.15],
    target: [0.0, 2.75, 0.0],
    fov: 51,
  },
  airlock_entry: {
    label: '气密门入场起点',
    pos: [0.0, 1.72, 16.05],
    target: [0.0, 2.25, 0.0],
    fov: 50,
  },
  containment_closeup: {
    label: '猩红收容舱特写',
    pos: [-0.22, 2.45, 4.55],
    target: [0.0, 2.42, 0.0],
    fov: 38,
  },
  overview_iso: {
    label: '全室轴测检查',
    pos: [-7.4, 5.85, 10.6],
    target: [0.0, 2.15, 1.4],
    fov: 50,
  },
  equipment_right: {
    label: '右侧监测与防化区',
    pos: [0.95, 2.1, 8.6],
    target: [5.3, 1.75, 3.6],
    fov: 44,
  },
};

function makeCanvas(w, h) {
  if (typeof document === 'undefined') return null;
  const c = document.createElement('canvas');
  c.width = w;
  c.height = h;
  return c;
}

function createProceduralTextures(THREE) {
  const textures = {};
  if (typeof document === 'undefined') return textures;

  // 1. Modular Sci-Fi Wall Panel (color + bump)
  {
    const c = makeCanvas(512, 512);
    const ctx = c.getContext('2d');
    ctx.fillStyle = '#aeb6bf';
    ctx.fillRect(0, 0, 512, 512);

    // Subtle brushed steel grain
    for (let i = 0; i < 1800; i++) {
      const x = Math.random() * 512;
      const y = Math.random() * 512;
      const a = 0.025 + Math.random() * 0.04;
      ctx.fillStyle = Math.random() > 0.5 ? `rgba(255,255,255,${a})` : `rgba(15,20,26,${a})`;
      ctx.fillRect(x, y, 2, 14 + Math.random() * 32);
    }

    // Panel grid seams
    ctx.strokeStyle = '#384048';
    ctx.lineWidth = 4;
    ctx.strokeRect(4, 4, 504, 504);
    ctx.beginPath();
    ctx.moveTo(256, 4); ctx.lineTo(256, 508);
    ctx.moveTo(4, 256); ctx.lineTo(508, 256);
    ctx.stroke();

    // Inner bevel highlights
    ctx.strokeStyle = 'rgba(236,244,250,0.42)';
    ctx.lineWidth = 2;
    ctx.strokeRect(10, 10, 238, 238);
    ctx.strokeRect(264, 10, 238, 238);
    ctx.strokeRect(10, 264, 238, 238);
    ctx.strokeRect(264, 264, 238, 238);

    // Rivets & red industrial stencil dashes
    ctx.fillStyle = '#4c545e';
    for (const rx of [22, 236, 276, 490]) {
      for (const ry of [22, 236, 276, 490]) {
        ctx.beginPath();
        ctx.arc(rx, ry, 2.8, 0, Math.PI * 2);
        ctx.fill();
      }
    }
    ctx.fillStyle = '#8c1f24';
    ctx.fillRect(24, 228, 46, 3);
    ctx.fillRect(278, 482, 34, 3);
    ctx.fillStyle = '#5f6770';
    ctx.fillRect(24, 235, 22, 2);

    const tex = new THREE.CanvasTexture(c);
    tex.wrapS = tex.wrapT = THREE.RepeatWrapping;
    tex.colorSpace = THREE.SRGBColorSpace;
    textures.wallColor = tex;

    const bc = makeCanvas(512, 512);
    const bctx = bc.getContext('2d');
    bctx.fillStyle = '#909090';
    bctx.fillRect(0, 0, 512, 512);
    bctx.strokeStyle = '#181818';
    bctx.lineWidth = 6;
    bctx.strokeRect(4, 4, 504, 504);
    bctx.beginPath();
    bctx.moveTo(256, 0); bctx.lineTo(256, 512);
    bctx.moveTo(0, 256); bctx.lineTo(512, 256);
    bctx.stroke();
    const btex = new THREE.CanvasTexture(bc);
    btex.wrapS = btex.wrapT = THREE.RepeatWrapping;
    textures.wallBump = btex;
  }

  // 2. Corrugated Hose Texture (paired with true 3D vertex corrugation!)
  {
    const makeRib = (lightHex, darkHex) => {
      const c = makeCanvas(256, 32);
      const ctx = c.getContext('2d');
      const g = ctx.createLinearGradient(0, 0, 256, 0);
      const n = 8;
      for (let i = 0; i < n; i++) {
        g.addColorStop(i / n, darkHex);
        g.addColorStop((i + 0.48) / n, lightHex);
        g.addColorStop((i + 0.9) / n, darkHex);
      }
      g.addColorStop(1, darkHex);
      ctx.fillStyle = g;
      ctx.fillRect(0, 0, 256, 32);
      const t = new THREE.CanvasTexture(c);
      t.wrapS = t.wrapT = THREE.RepeatWrapping;
      t.colorSpace = THREE.SRGBColorSpace;
      return t;
    };
    textures.hoseWhite = makeRib('#e0e6ed', '#6c747e');
    textures.hoseDark = makeRib('#2d3138', '#0a0c0f');
  }

  // 3. Yellow-Black Hazard Stripe Texture
  {
    const c = makeCanvas(256, 128);
    const ctx = c.getContext('2d');
    ctx.fillStyle = '#d49a1a';
    ctx.fillRect(0, 0, 256, 128);
    ctx.fillStyle = '#15171b';
    for (let x = -128; x < 384; x += 36) {
      ctx.beginPath();
      ctx.moveTo(x, 0);
      ctx.lineTo(x + 18, 0);
      ctx.lineTo(x - 46, 128);
      ctx.lineTo(x - 64, 128);
      ctx.closePath();
      ctx.fill();
    }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping;
    t.colorSpace = THREE.SRGBColorSpace;
    textures.hazard = t;
  }

  // 4. Ventilation Louver Slats
  {
    const c = makeCanvas(128, 256);
    const ctx = c.getContext('2d');
    ctx.fillStyle = '#1a1e24';
    ctx.fillRect(0, 0, 128, 256);
    for (let y = 5; y < 252; y += 10) {
      ctx.fillStyle = '#5c6570';
      ctx.fillRect(6, y, 116, 3);
      ctx.fillStyle = '#090b0e';
      ctx.fillRect(6, y + 3, 116, 4);
    }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping;
    t.colorSpace = THREE.SRGBColorSpace;
    textures.louver = t;
  }

  // 5. Industrial Lab Floor + Subtle Cloth Wrinkle Bump for Hazmat Suits
  {
    const c = makeCanvas(512, 512);
    const ctx = c.getContext('2d');
    ctx.fillStyle = '#474e57';
    ctx.fillRect(0, 0, 512, 512);
    for (let i = 0; i < 2400; i++) {
      const a = 0.025 + Math.random() * 0.045;
      ctx.fillStyle = Math.random() > 0.5 ? `rgba(210,220,230,${a})` : `rgba(8,10,13,${a})`;
      ctx.fillRect(Math.random() * 512, Math.random() * 512, 5, 5);
    }
    ctx.strokeStyle = '#1f2329';
    ctx.lineWidth = 4;
    for (let k = 0; k <= 512; k += 128) {
      ctx.beginPath(); ctx.moveTo(k, 0); ctx.lineTo(k, 512); ctx.stroke();
      ctx.beginPath(); ctx.moveTo(0, k); ctx.lineTo(512, k); ctx.stroke();
    }
    const t = new THREE.CanvasTexture(c);
    t.wrapS = t.wrapT = THREE.RepeatWrapping;
    t.repeat.set(6, 6);
    t.colorSpace = THREE.SRGBColorSpace;
    textures.floorMatte = t;

    // Subtle fabric crease bump for cleanroom hazmat suits
    const fc = makeCanvas(256, 256);
    const fctx = fc.getContext('2d');
    fctx.fillStyle = '#808080';
    fctx.fillRect(0, 0, 256, 256);
    for (let i = 0; i < 45; i++) {
      const y = Math.random() * 256;
      const g = fctx.createLinearGradient(0, y - 8, 0, y + 8);
      g.addColorStop(0, 'rgba(128,128,128,0)');
      g.addColorStop(0.5, i % 2 === 0 ? 'rgba(215,215,215,0.45)' : 'rgba(55,55,55,0.45)');
      g.addColorStop(1, 'rgba(128,128,128,0)');
      fctx.fillStyle = g;
      fctx.fillRect(0, y - 8, 256, 16);
    }
    const ftex = new THREE.CanvasTexture(fc);
    ftex.wrapS = ftex.wrapT = THREE.RepeatWrapping;
    textures.suitBump = ftex;
  }

  // 6. Diagnostic Monitor Screen Texture
  {
    const c = makeCanvas(256, 160);
    const ctx = c.getContext('2d');
    ctx.fillStyle = '#07131a';
    ctx.fillRect(0, 0, 256, 160);
    ctx.strokeStyle = '#38bdf8';
    ctx.lineWidth = 2;
    ctx.strokeRect(8, 8, 240, 144);
    ctx.fillStyle = '#991b1b';
    ctx.fillRect(16, 18, 108, 22);
    ctx.fillStyle = '#f8fafc';
    ctx.font = 'bold 11px monospace';
    ctx.fillText('SITE-02 LOCK', 22, 33);
    ctx.strokeStyle = '#ef4444';
    ctx.beginPath();
    for (let x = 16; x < 240; x += 6) {
      const y = 92 + Math.sin(x * 0.14) * 18 + Math.cos(x * 0.37) * 8;
      if (x === 16) ctx.moveTo(x, y); else ctx.lineTo(x, y);
    }
    ctx.stroke();
    ctx.fillStyle = '#7dd3fc';
    for (let r = 0; r < 4; r++) {
      ctx.fillRect(16, 122 + r * 7, 64 + (r * 37) % 110, 3);
    }
    const t = new THREE.CanvasTexture(c);
    t.colorSpace = THREE.SRGBColorSpace;
    textures.screen = t;
  }

  return textures;
}

function createMaterials(THREE, tex) {
  const wallColor = tex.wallColor ? tex.wallColor.clone() : null;
  if (wallColor) { wallColor.repeat.set(2, 2); wallColor.needsUpdate = true; }
  const wallBump = tex.wallBump ? tex.wallBump.clone() : null;
  if (wallBump) { wallBump.repeat.set(2, 2); wallBump.needsUpdate = true; }

  const m = {
    wallPanel: new THREE.MeshStandardMaterial({
      name: 'M_WallPanel_ColdWhite',
      color: 0xc2cad3,
      map: wallColor || null,
      bumpMap: wallBump || null,
      bumpScale: 0.04,
      metalness: 0.24,
      roughness: 0.56,
    }),
    wallInset: new THREE.MeshStandardMaterial({
      name: 'M_WallInset_Grey',
      color: 0x6b7480,
      metalness: 0.42,
      roughness: 0.48,
    }),
    wallDark: new THREE.MeshStandardMaterial({
      name: 'M_WallDark_Recess',
      color: 0x1e2228,
      metalness: 0.55,
      roughness: 0.54,
    }),
    louver: new THREE.MeshStandardMaterial({
      name: 'M_Louver_Vent',
      color: 0x8a939e,
      map: tex.louver || null,
      metalness: 0.48,
      roughness: 0.48,
    }),
    floorMatte: new THREE.MeshStandardMaterial({
      name: 'M_FloorTile_MatteLab',
      color: 0x58606a,
      map: tex.floorMatte || null,
      metalness: 0.16,
      roughness: 0.72,
    }),
    floorCenterGloss: new THREE.MeshStandardMaterial({
      name: 'M_FloorChannel_DarkMetal',
      color: 0x111419,
      metalness: 0.86,
      roughness: 0.14,
    }),
    chamberBase: new THREE.MeshStandardMaterial({
      name: 'M_ChamberBase_TitaniumDark',
      color: 0x565e68,
      metalness: 0.48,
      roughness: 0.42,
    }),
    chamberTrim: new THREE.MeshStandardMaterial({
      name: 'M_Frame_Gunmetal',
      color: 0x1f242b,
      metalness: 0.74,
      roughness: 0.32,
    }),
    crownSteel: new THREE.MeshStandardMaterial({
      name: 'M_Crown_HeavySteel',
      color: 0x9aa4ae,
      metalness: 0.5,
      roughness: 0.38,
    }),
    hazard: new THREE.MeshStandardMaterial({
      name: 'M_Hazard_Stripe',
      color: 0xffffff,
      map: tex.hazard || null,
      metalness: 0.14,
      roughness: 0.48,
    }),
    glass: new THREE.MeshStandardMaterial({
      name: 'M_ChamberGlass_Tempered',
      color: 0xb80e16,
      emissive: 0x2a0204,
      emissiveIntensity: 0.42,
      metalness: 0.15,
      roughness: 0.08,
      transparent: true,
      opacity: 0.3,
      depthWrite: false,
      side: THREE.DoubleSide,
    }),
    emissiveRedBright: new THREE.MeshStandardMaterial({
      name: 'M_Emissive_RedRing',
      color: 0xffd0d0,
      emissive: 0xdc0c14,
      emissiveIntensity: 3.0,
      roughness: 0.2,
    }),
    emissiveRedPanel: new THREE.MeshStandardMaterial({
      name: 'M_Emissive_RedWarningPanel',
      color: 0x450508,
      emissive: 0xb80a12,
      emissiveIntensity: 2.0,
      roughness: 0.28,
    }),
    emissiveWhite: new THREE.MeshStandardMaterial({
      name: 'M_Emissive_ColdWhiteTube',
      color: 0xf4f9ff,
      emissive: 0xe2f2ff,
      emissiveIntensity: 3.2,
      roughness: 0.18,
    }),
    emissiveSkylight: new THREE.MeshStandardMaterial({
      name: 'M_Emissive_Skylight',
      color: 0xf4f9ff,
      emissive: 0xe0eefb,
      emissiveIntensity: 2.6,
      roughness: 0.25,
    }),
    emissiveSensorRed: new THREE.MeshStandardMaterial({
      name: 'M_Emissive_SensorRed',
      color: 0x991218,
      emissive: 0xc81018,
      emissiveIntensity: 1.5,
      roughness: 0.25,
    }),
    hoseWhite: new THREE.MeshStandardMaterial({
      name: 'M_Conduit_WhiteCorrugated',
      color: 0xd9e0e8,
      map: tex.hoseWhite || null,
      metalness: 0.22,
      roughness: 0.44,
    }),
    hoseDark: new THREE.MeshStandardMaterial({
      name: 'M_Conduit_DarkCorrugated',
      color: 0x202329,
      map: tex.hoseDark || null,
      metalness: 0.36,
      roughness: 0.56,
    }),
    anomalyCore: new THREE.MeshStandardMaterial({
      name: 'M_Anomaly_ObsidianOrganic',
      color: 0x0b0406,
      emissive: 0x1a0204,
      emissiveIntensity: 0.45,
      metalness: 0.58,
      roughness: 0.2,
    }),
    anomalyTendril: new THREE.MeshStandardMaterial({
      name: 'M_Anomaly_FleshCrimson',
      color: 0x180507,
      emissive: 0x3b0409,
      emissiveIntensity: 0.55,
      metalness: 0.42,
      roughness: 0.26,
    }),
    hazmatSuit: new THREE.MeshStandardMaterial({
      name: 'M_Suit_HazmatWhite',
      color: 0xcfd6de,
      bumpMap: tex.suitBump || null,
      bumpScale: 0.025,
      metalness: 0.04,
      roughness: 0.82,
    }),
    hazmatVisor: new THREE.MeshStandardMaterial({
      name: 'M_Visor_Polycarbonate',
      color: 0x0c1016,
      metalness: 0.88,
      roughness: 0.1,
    }),
    hazmatGlove: new THREE.MeshStandardMaterial({
      name: 'M_Glove_Butyl',
      color: 0x14171c,
      metalness: 0.1,
      roughness: 0.62,
    }),
    redAccent: new THREE.MeshStandardMaterial({
      name: 'M_Accent_RedHandle',
      color: 0xb91c1c,
      metalness: 0.25,
      roughness: 0.36,
    }),
    screen: new THREE.MeshStandardMaterial({
      name: 'M_Console_EmissiveScreen',
      color: 0xffffff,
      map: tex.screen || null,
      emissive: 0x7dd3fc,
      emissiveMap: tex.screen || null,
      emissiveIntensity: 1.15,
      roughness: 0.22,
    }),
  };

  if (m.hoseWhite.map) {
    m.hoseWhite.map = m.hoseWhite.map.clone();
    m.hoseWhite.map.repeat.set(8, 1);
    m.hoseWhite.map.needsUpdate = true;
  }
  if (m.hoseDark.map) {
    m.hoseDark.map = m.hoseDark.map.clone();
    m.hoseDark.map.repeat.set(10, 1);
    m.hoseDark.map.needsUpdate = true;
  }

  return m;
}

function addBox(THREE, parent, w, h, d, x, y, z, mat, name = '') {
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
  mesh.position.set(x, y, z);
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  if (name) mesh.name = name;
  parent.add(mesh);
  return mesh;
}

function addCyl(THREE, parent, rTop, rBot, h, segs, x, y, z, mat, name = '') {
  const mesh = new THREE.Mesh(new THREE.CylinderGeometry(rTop, rBot, h, segs), mat);
  mesh.position.set(x, y, z);
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  if (name) mesh.name = name;
  parent.add(mesh);
  return mesh;
}

// True 3D geometric corrugated flexible duct (displaces TubeGeometry rings radially!)
function createCorrugatedTubeGeometry(THREE, curve, tubularSegments, radius, radialSegments, ribCycles, ribAmp = 0.1) {
  const geom = new THREE.TubeGeometry(curve, tubularSegments, radius, radialSegments, false);
  const pos = geom.attributes.position;
  const frames = curve.computeFrenetFrames(tubularSegments, false);
  const center = new THREE.Vector3();
  const v = new THREE.Vector3();

  for (let i = 0; i <= tubularSegments; i++) {
    const u = i / tubularSegments;
    curve.getPointAt(u, center);
    // Smooth rib modulation, tapered cleanly to 0 at pipe socket ends
    const endFade = Math.min(1, u * 18, (1 - u) * 18);
    const scale = 1 + ribAmp * endFade * Math.sin(u * ribCycles * Math.PI * 2);
    for (let j = 0; j <= radialSegments; j++) {
      const idx = i * (radialSegments + 1) + j;
      v.fromBufferAttribute(pos, idx);
      v.sub(center).multiplyScalar(scale).add(center);
      pos.setXYZ(idx, v.x, v.y, v.z);
    }
  }
  // Suppress unused warning on frames
  void frames;
  geom.computeVertexNormals();
  return geom;
}

function buildRoomShell(THREE, mat) {
  const group = new THREE.Group();
  group.name = 'Room_Shell';

  const W = 18.0;
  const H = 7.4;
  const zBack = -2.4;
  const zFront = 13.4; // Airlock wall behind hero_reference (z=11.15)
  const D = zFront - zBack; // 15.8m
  const zCenter = (zBack + zFront) * 0.5;

  // Floor slab
  addBox(THREE, group, W + 0.8, 0.24, D + 0.8, 0, -0.12, zCenter, mat.floorMatte, 'Floor_Slab');

  // Reflective dark metal central walkway catching crimson chamber light
  addBox(THREE, group, 3.35, 0.025, D - 1.2, 0, 0.012, zCenter + 0.3, mat.floorCenterGloss, 'Floor_Center_Walkway');
  for (const sx of [-1.72, 1.72]) {
    addBox(THREE, group, 0.14, 0.045, D - 1.2, sx, 0.022, zCenter + 0.3, mat.chamberTrim, 'Floor_Channel_Rail');
  }
  for (let z = 1.6; z <= 12.2; z += 1.45) {
    addBox(THREE, group, 3.3, 0.032, 0.045, 0, 0.016, z, mat.chamberTrim, 'Floor_Walkway_Seam');
  }

  // Back wall (-Z = -2.4)
  addBox(THREE, group, W, H, 0.3, 0, H / 2, zBack - 0.15, mat.wallPanel, 'BackWall_Main');
  for (const px of [-7.8, -5.8, -4.35, -2.35, 2.35, 4.35, 5.8, 7.8]) {
    addBox(THREE, group, 0.34, H, 0.24, px, H / 2, zBack + 0.06, mat.wallInset, 'BackWall_Pilaster');
  }
  addBox(THREE, group, W, 0.34, 0.22, 0, 4.95, zBack + 0.08, mat.wallInset, 'BackWall_HeaderBeam');
  addBox(THREE, group, W, 0.55, 0.22, 0, 0.28, zBack + 0.08, mat.chamberTrim, 'BackWall_Baseboard');

  // Tall louvered ventilation bays on back wall
  for (const vx of [-5.1, 5.1]) {
    addBox(THREE, group, 1.18, 2.6, 0.14, vx, 2.65, zBack + 0.08, mat.wallDark, 'BackWall_VentFrame');
    addBox(THREE, group, 0.98, 2.4, 0.16, vx, 2.65, zBack + 0.11, mat.louver, 'BackWall_VentLouver');
  }
  for (const hx of [-5.05, 5.05]) {
    const hatch = addCyl(THREE, group, 0.36, 0.36, 0.08, 20, hx, 0.96, zBack + 0.06, mat.wallInset, 'BackWall_Hatch');
    hatch.rotation.x = Math.PI / 2;
  }

  // Left Wall (-X = -9.0) with crimson recessed observation bay
  const xL = -W / 2;
  addBox(THREE, group, 0.35, H, D, xL - 0.18, H / 2, zCenter, mat.wallPanel, 'LeftWall_Main');
  for (let z = -1.6; z <= 12.0; z += 2.6) {
    addBox(THREE, group, 0.45, H, 0.34, xL + 0.18, H / 2, z, mat.wallInset, 'LeftWall_Rib');
  }
  // Upper recessed crimson observation bay (visible prominently on left of hero shot!)
  addBox(THREE, group, 0.6, 2.85, 4.2, xL + 0.14, 3.85, 5.2, mat.wallDark, 'LeftWall_RedBay_Frame');
  addBox(THREE, group, 0.12, 2.4, 3.65, xL + 0.05, 3.85, 5.2, mat.emissiveRedPanel, 'LeftWall_RedBay_Glow');
  const leftFan = addCyl(THREE, group, 0.62, 0.62, 0.28, 20, xL + 0.24, 3.35, 1.65, mat.chamberTrim, 'LeftWall_ExhaustDrum');
  leftFan.rotation.z = Math.PI / 2;
  addBox(THREE, group, 0.58, 1.45, 2.1, xL + 0.28, 5.85, 5.5, mat.wallInset, 'LeftWall_UpperHousing');

  // Right Wall (+X = +9.0) with bright clinical white HVAC alcove & horizontal fluorescent tube
  const xR = W / 2;
  addBox(THREE, group, 0.35, H, D, xR + 0.18, H / 2, zCenter, mat.wallPanel, 'RightWall_Main');
  for (let z = -1.6; z <= 12.0; z += 2.6) {
    addBox(THREE, group, 0.45, H, 0.34, xR - 0.18, H / 2, z, mat.wallInset, 'RightWall_Rib');
  }
  addBox(THREE, group, 0.72, 2.45, 4.8, xR - 0.16, 4.85, 4.3, mat.wallDark, 'RightWall_HVAC_Recess');
  const hvacTank = addCyl(THREE, group, 0.58, 0.58, 3.8, 16, xR - 0.42, 4.95, 4.3, mat.crownSteel, 'RightWall_HVAC_Cylinder');
  hvacTank.rotation.x = Math.PI / 2;
  addBox(THREE, group, 0.08, 1.9, 4.0, xR - 0.05, 4.85, 4.3, mat.emissiveSkylight, 'RightWall_UpperGlow');
  // Iconic horizontal white fluorescent fixture on right wall
  addBox(THREE, group, 0.26, 0.24, 5.0, xR - 0.22, 2.8, 4.8, mat.chamberTrim, 'RightWall_Fluorescent_Fixture');
  addBox(THREE, group, 0.16, 0.16, 4.8, xR - 0.34, 2.75, 4.8, mat.emissiveWhite, 'RightWall_Fluorescent_Tube');

  // Ceiling with deep bright central skylight well
  addBox(THREE, group, W, 0.35, D, 0, H + 0.5, zCenter, mat.wallDark, 'Ceiling_TopSlab');
  addBox(THREE, group, 4.7, 0.65, D, -6.65, H - 0.24, zCenter, mat.wallInset, 'Ceiling_Soffit_Left');
  addBox(THREE, group, 4.7, 0.65, D, 6.65, H - 0.24, zCenter, mat.wallInset, 'Ceiling_Soffit_Right');
  for (const side of [-1, 1]) {
    const beam = addBox(THREE, group, 1.45, 0.52, D, side * 8.2, H - 0.74, zCenter, mat.wallPanel, `Ceiling_Cornice_${side < 0 ? 'L' : 'R'}`);
    beam.rotation.z = side * 0.55;
  }
  addBox(THREE, group, 8.2, 0.12, 6.4, 0, H + 0.2, 0.9, mat.emissiveSkylight, 'Ceiling_Skylight_Panel');
  for (let z = -1.6; z <= 4.4; z += 1.8) {
    addBox(THREE, group, 9.0, 0.38, 0.28, 0, H - 0.05, z, mat.wallPanel, 'Ceiling_Skylight_Rib');
  }
  for (const bx of [-4.15, 4.15]) {
    addBox(THREE, group, 0.34, 0.48, D, bx, H - 0.12, zCenter, mat.wallPanel, 'Ceiling_Longitudinal_Beam');
  }

  // Front Entry Wall (+Z = 13.4) with Heavy SCP:SL Blast Airlock Doors
  const airlockGroup = new THREE.Group();
  airlockGroup.name = 'Airlock_Assembly';
  addBox(THREE, airlockGroup, 7.3, H, 0.44, -5.35, H / 2, zFront, mat.wallPanel, 'AirlockWall_Left');
  addBox(THREE, airlockGroup, 7.3, H, 0.44, 5.35, H / 2, zFront, mat.wallPanel, 'AirlockWall_Right');
  addBox(THREE, airlockGroup, 3.6, H - 3.85, 0.44, 0, 3.85 + (H - 3.85) / 2, zFront, mat.wallPanel, 'AirlockWall_Header');
  addBox(THREE, airlockGroup, 0.36, 4.05, 0.68, -1.86, 2.02, zFront, mat.chamberTrim, 'AirlockFrame_Left');
  addBox(THREE, airlockGroup, 0.36, 4.05, 0.68, 1.86, 2.02, zFront, mat.chamberTrim, 'AirlockFrame_Right');
  addBox(THREE, airlockGroup, 4.08, 0.4, 0.72, 0, 4.02, zFront, mat.chamberTrim, 'AirlockFrame_Lintel');
  addBox(THREE, airlockGroup, 3.45, 0.16, 0.74, 0, 4.02, zFront, mat.hazard, 'Airlock_Hazard_Header');
  addBox(THREE, airlockGroup, 0.68, 0.14, 0.16, 0, 4.38, zFront - 0.3, mat.emissiveRedBright, 'Airlock_StatusLight_In');
  addBox(THREE, airlockGroup, 0.68, 0.14, 0.16, 0, 4.38, zFront + 0.3, mat.emissiveRedBright, 'Airlock_StatusLight_Out');

  const buildDoorLeaf = (side) => {
    const leaf = new THREE.Group();
    leaf.name = side < 0 ? 'Airlock_Door_Left' : 'Airlock_Door_Right';
    leaf.position.set(side * 0.86, 0, zFront);
    addBox(THREE, leaf, 1.72, 3.82, 0.26, 0, 1.91, 0, mat.crownSteel, 'Door_Slab');
    addBox(THREE, leaf, 1.4, 1.25, 0.32, 0, 2.78, 0, mat.wallInset, 'Door_UpperArmor');
    addBox(THREE, leaf, 1.4, 1.15, 0.32, 0, 0.96, 0, mat.wallInset, 'Door_LowerArmor');
    addBox(THREE, leaf, 1.68, 0.18, 0.3, 0, 1.88, 0, mat.hazard, 'Door_CenterStripe');
    addBox(THREE, leaf, 0.12, 3.78, 0.34, -side * 0.8, 1.91, 0, mat.chamberTrim, 'Door_SealBar');
    return leaf;
  };
  const doorLeft = buildDoorLeaf(-1);
  const doorRight = buildDoorLeaf(1);
  airlockGroup.add(doorLeft, doorRight);

  // Exterior Entry Vestibule / Corridor (z = 13.4 to 17.2) so airlock_entry shot is enclosed & atmospheric
  const vestGroup = new THREE.Group();
  vestGroup.name = 'Airlock_Exterior_Vestibule';
  const vZ0 = zFront;
  const vLen = 3.8;
  const vZc = vZ0 + vLen / 2;
  const vW = 4.6;
  const vH = 4.5;
  addBox(THREE, vestGroup, vW + 0.6, 0.24, vLen, 0, -0.12, vZc, mat.floorMatte, 'Vestibule_Floor');
  addBox(THREE, vestGroup, 2.8, 0.025, vLen, 0, 0.012, vZc, mat.floorCenterGloss, 'Vestibule_Walkway');
  addBox(THREE, vestGroup, vW + 0.6, 0.28, vLen, 0, vH + 0.14, vZc, mat.wallDark, 'Vestibule_Ceiling');
  addBox(THREE, vestGroup, 0.3, vH, vLen, -vW / 2 - 0.15, vH / 2, vZc, mat.wallPanel, 'Vestibule_Wall_L');
  addBox(THREE, vestGroup, 0.3, vH, vLen, vW / 2 + 0.15, vH / 2, vZc, mat.wallPanel, 'Vestibule_Wall_R');
  addBox(THREE, vestGroup, vW + 0.6, vH, 0.3, 0, vH / 2, vZ0 + vLen + 0.15, mat.wallDark, 'Vestibule_RearCap');
  for (const rz of [vZ0 + 1.25, vZ0 + 2.65]) {
    addBox(THREE, vestGroup, 0.22, vH, 0.24, -vW / 2 + 0.06, vH / 2, rz, mat.wallInset, 'Vestibule_Rib_L');
    addBox(THREE, vestGroup, 0.22, vH, 0.24, vW / 2 - 0.06, vH / 2, rz, mat.wallInset, 'Vestibule_Rib_R');
    addBox(THREE, vestGroup, vW, 0.22, 0.24, 0, vH - 0.11, rz, mat.wallInset, 'Vestibule_CeilRib');
  }
  addBox(THREE, vestGroup, 1.8, 0.08, 0.28, 0, vH - 0.04, vZ0 + 1.9, mat.emissiveWhite, 'Vestibule_OverheadLamp');
  airlockGroup.add(vestGroup);

  group.add(airlockGroup);

  return { group, doorLeft, doorRight };
}

function buildContainmentChamber(THREE, mat) {
  const group = new THREE.Group();
  group.name = 'Containment_Chamber';

  // 1. Multi-Tier Industrial Base Plinth (y = 0 to 0.86)
  const baseGroup = new THREE.Group();
  baseGroup.name = 'Chamber_Base_Plinth';
  addBox(THREE, baseGroup, 5.15, 0.18, 3.92, 0, 0.09, 0, mat.chamberTrim, 'Base_FootFlange');
  addBox(THREE, baseGroup, 4.9, 0.56, 3.68, 0, 0.46, 0, mat.chamberBase, 'Base_CoreBlock');
  addBox(THREE, baseGroup, 5.02, 0.14, 3.8, 0, 0.79, 0, mat.crownSteel, 'Base_TopDeck');
  for (let i = -3; i <= 3; i++) {
    addBox(THREE, baseGroup, 0.48, 0.34, 0.08, i * 0.64, 0.46, 1.85, mat.wallDark, 'Base_FrontRib');
  }
  for (const sx of [-1.72, -1.06, 1.06, 1.72]) {
    const collar = addCyl(THREE, baseGroup, 0.21, 0.23, 0.24, 16, sx, 0.26, 1.92, mat.chamberTrim, 'Base_IntakeCollar');
    collar.rotation.x = Math.PI / 2;
  }
  group.add(baseGroup);

  // 2. Central Tempered Glass Enclosure (y = 0.86 to 3.92)
  const glassGroup = new THREE.Group();
  glassGroup.name = 'Chamber_Glass_Box';
  const gW = 4.24;
  const gH = 3.06;
  const gD = 3.12;
  const gY = 0.86 + gH / 2;

  addBox(THREE, glassGroup, gW, gH, 0.05, 0, gY, gD / 2, mat.glass, 'Glass_Front');
  addBox(THREE, glassGroup, gW, gH, 0.05, 0, gY, -gD / 2, mat.glass, 'Glass_Rear');
  addBox(THREE, glassGroup, 0.05, gH, gD, -gW / 2, gY, 0, mat.glass, 'Glass_Left');
  addBox(THREE, glassGroup, 0.05, gH, gD, gW / 2, gY, 0, mat.glass, 'Glass_Right');

  for (const sx of [-1, 1]) {
    for (const sz of [-1, 1]) {
      addBox(THREE, glassGroup, 0.14, gH + 0.06, 0.14, sx * (gW / 2), gY, sz * (gD / 2), mat.chamberTrim, 'Glass_CornerPost');
    }
  }
  for (const mx of [-1.06, 0.0, 1.06]) {
    addBox(THREE, glassGroup, 0.032, gH, 0.06, mx, gY, gD / 2 + 0.01, mat.chamberTrim, 'Glass_FrontMullion');
    addBox(THREE, glassGroup, 0.032, gH, 0.06, mx, gY, -gD / 2 - 0.01, mat.chamberTrim, 'Glass_RearMullion');
  }

  // Deep Crimson Overhead Light Disc + Inner Halo + Back Wall Lower Red Strips
  const topLightDisc = addCyl(THREE, glassGroup, 1.38, 1.38, 0.08, 32, 0, 3.86, 0, mat.emissiveRedBright, 'Chamber_TopRedDisc');
  topLightDisc.castShadow = false;
  const haloRing = new THREE.Mesh(new THREE.TorusGeometry(1.16, 0.04, 12, 36), mat.emissiveRedBright);
  haloRing.name = 'Chamber_InnerRedHalo';
  haloRing.rotation.x = Math.PI / 2;
  haloRing.position.set(0, 3.38, -0.32);
  glassGroup.add(haloRing);

  addBox(THREE, glassGroup, 3.7, 0.44, 0.06, 0, 1.18, -gD / 2 + 0.08, mat.emissiveRedPanel, 'Chamber_RearRedLightStrip');
  addBox(THREE, glassGroup, 3.85, 0.06, 2.82, 0, 0.89, 0, mat.wallDark, 'Chamber_InnerFloor');

  // Internal Chamber Lab Apparatus
  const innerProps = new THREE.Group();
  innerProps.name = 'Chamber_Internal_Apparatus';
  addBox(THREE, innerProps, 0.92, 0.28, 0.46, -1.25, 1.04, -0.35, mat.chamberTrim, 'Inner_SpecimenCradle');
  const cradleCyl = addCyl(THREE, innerProps, 0.14, 0.18, 0.72, 14, -1.25, 1.18, -0.35, mat.anomalyCore, 'Inner_SpecimenCasing');
  cradleCyl.rotation.z = Math.PI / 2.2;
  const cols = [
    [0.12, 0.42, -0.1, 0.13],
    [0.42, 0.74, -0.35, 0.055],
    [0.62, 0.56, 0.15, 0.085],
    [0.88, 0.48, -0.2, 0.1],
    [1.18, 0.64, -0.45, 0.08],
    [1.42, 0.38, 0.1, 0.11],
    [-0.55, 0.34, -0.4, 0.085],
  ];
  cols.forEach(([cx, ch, cz, cr], idx) => {
    addCyl(THREE, innerProps, cr, cr * 1.05, ch, 14, cx, 0.91 + ch / 2, cz, idx % 2 === 0 ? mat.chamberTrim : mat.crownSteel, `Inner_LabColumn_${idx}`);
  });
  glassGroup.add(innerProps);
  group.add(glassGroup);

  // 3. Heavy Overhang Hood & Central Manifold Crown (y = 3.92 to 7.15)
  const crownGroup = new THREE.Group();
  crownGroup.name = 'Chamber_Manifold_Crown';

  addBox(THREE, crownGroup, 5.2, 0.48, 3.88, 0, 4.16, 0, mat.chamberBase, 'Crown_OverhangHood');
  addBox(THREE, crownGroup, 4.7, 0.22, 3.48, 0, 4.5, 0, mat.crownSteel, 'Crown_UpperStep');
  addBox(THREE, crownGroup, 0.72, 0.26, 0.08, -1.85, 4.17, 1.95, mat.louver, 'Crown_FrontVent_L');
  addBox(THREE, crownGroup, 0.72, 0.26, 0.08, 1.85, 4.17, 1.95, mat.louver, 'Crown_FrontVent_R');
  addBox(THREE, crownGroup, 2.38, 0.24, 0.08, 0, 4.17, 1.95, mat.wallDark, 'Crown_FrontCenterSlot');

  addCyl(THREE, crownGroup, 1.75, 2.08, 0.74, 12, 0, 4.95, 0, mat.crownSteel, 'Manifold_LowerDrum');
  addCyl(THREE, crownGroup, 1.58, 1.68, 1.42, 12, 0, 5.98, 0, mat.wallPanel, 'Manifold_UpperDrum');
  addCyl(THREE, crownGroup, 1.78, 1.78, 0.22, 12, 0, 5.28, 0, mat.chamberTrim, 'Manifold_ClampRing_Low');
  addCyl(THREE, crownGroup, 1.68, 1.68, 0.22, 12, 0, 6.55, 0, mat.chamberTrim, 'Manifold_ClampRing_High');

  // Front square mechanical hub housing with the iconic yellow/black hazard badge
  addBox(THREE, crownGroup, 1.38, 1.62, 0.88, 0, 5.72, 1.5, mat.wallPanel, 'Manifold_FrontHub');
  addBox(THREE, crownGroup, 0.96, 0.36, 0.08, 0, 5.8, 1.96, mat.wallDark, 'Manifold_HazardFrame');
  addBox(THREE, crownGroup, 0.56, 0.24, 0.09, 0, 5.8, 1.97, mat.hazard, 'Manifold_HazardBadge');

  for (let i = 0; i < 10; i++) {
    const a = (i / 10) * Math.PI * 2;
    const clamp = addBox(THREE, crownGroup, 0.3, 0.68, 0.38, Math.cos(a) * 1.76, 5.18, Math.sin(a) * 1.76, mat.chamberTrim, `Manifold_SocketClamp_${i}`);
    clamp.rotation.y = -a;
  }

  group.add(crownGroup);
  return group;
}

function buildConduitNetwork(THREE, mat) {
  const group = new THREE.Group();
  group.name = 'Conduit_Network';

  const addCorrugatedPipe = (pts, radius, material, name, tubularSegs = 68, ribCycles = 26, withFlange = true) => {
    const vecs = pts.map(([x, y, z]) => new THREE.Vector3(x, y, z));
    const curve = new THREE.CatmullRomCurve3(vecs);
    const geom = createCorrugatedTubeGeometry(THREE, curve, tubularSegs, radius, 12, ribCycles, 0.11);
    const mesh = new THREE.Mesh(geom, material);
    mesh.name = name;
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    group.add(mesh);

    if (withFlange) {
      const p0 = curve.getPoint(0.03);
      const t0 = curve.getTangent(0.03).normalize();
      const flange = new THREE.Mesh(new THREE.CylinderGeometry(radius * 1.42, radius * 1.42, 0.26, 14), mat.chamberTrim);
      flange.position.copy(p0);
      flange.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), t0);
      flange.castShadow = true;
      group.add(flange);
    }
    return mesh;
  };

  // 14 Dramatic Symmetrical Radial Ceiling Corrugated White Pipes (sockets flush outside hub/drum r>=1.85!)
  const rightCeilingSpecs = [
    [[0.48, 6.22, 1.88], [0.74, 6.75, 1.72], [1.0, 7.55, 1.42]],
    [[1.15, 5.72, 1.65], [1.82, 6.52, 1.56], [2.62, 7.55, 1.22]],
    [[1.76, 5.64, 1.04], [3.32, 6.55, 1.48], [5.35, 5.85, 1.9], [6.95, 6.82, 1.8], [7.65, 7.55, 1.55]],
    [[1.88, 5.26, 0.78], [3.78, 5.32, 1.16], [5.9, 4.95, 1.75], [7.75, 6.02, 2.05], [8.85, 7.25, 2.15]],
    [[1.96, 4.86, 0.42], [3.5, 4.46, 0.54], [5.35, 4.9, 0.25], [7.1, 6.25, -0.25], [8.0, 7.55, -0.55]],
    [[1.62, 5.75, -0.92], [2.65, 6.72, -1.05], [4.1, 7.55, -1.25]],
    [[1.82, 5.98, 0.16], [3.72, 6.88, 0.34], [5.95, 7.0, 0.75], [7.65, 7.55, 1.05]],
  ];

  rightCeilingSpecs.forEach((pts, idx) => {
    const r = idx === 2 || idx === 3 ? 0.23 : 0.19;
    const ribs = idx >= 2 && idx <= 4 ? 34 : 22;
    addCorrugatedPipe(pts, r, mat.hoseWhite, `CeilingPipe_R_${idx + 1}`, 72, ribs, true);
    addCorrugatedPipe(pts.map(([x, y, z]) => [-x, y, z]), r, mat.hoseWhite, `CeilingPipe_L_${idx + 1}`, 72, ribs, true);
  });

  // Floor Corrugated White Pipes emerging from Base Plinth (routed cleanly clear of personnel feet!)
  const rightFloorWhite = [
    [[1.08, 0.24, 1.88], [1.95, 0.2, 2.95], [3.85, 0.19, 3.35], [6.15, 0.19, 3.45], [8.85, 0.22, 3.5]],
    [[1.72, 0.24, 1.85], [2.55, 0.19, 2.65], [4.5, 0.18, 2.95], [6.85, 0.18, 3.05], [8.85, 0.22, 3.1]],
    [[2.28, 0.22, 1.18], [3.65, 0.18, 1.28], [5.75, 0.18, 1.32], [8.85, 0.2, 1.38]],
  ];
  rightFloorWhite.forEach((pts, idx) => {
    addCorrugatedPipe(pts, 0.165, mat.hoseWhite, `FloorPipe_White_R_${idx + 1}`, 56, 28, false);
    addCorrugatedPipe(pts.map(([x, y, z]) => [-x, y, z]), 0.165, mat.hoseWhite, `FloorPipe_White_L_${idx + 1}`, 56, 28, false);
  });

  // Thick Dark Foreground Corrugated Hoses framing bottom left & right of hero shot
  const rightDarkFg = [
    [[1.95, 0.25, 4.35], [3.35, 0.24, 5.25], [5.55, 0.25, 6.0], [7.65, 0.26, 6.45], [8.95, 0.29, 6.65]],
    [[1.65, 0.23, 4.95], [3.25, 0.22, 5.95], [5.75, 0.23, 6.85], [8.95, 0.27, 7.35]],
  ];
  rightDarkFg.forEach((pts, idx) => {
    addCorrugatedPipe(pts, idx === 0 ? 0.23 : 0.19, mat.hoseDark, `FloorPipe_Dark_R_${idx + 1}`, 56, 32, false);
    addCorrugatedPipe(pts.map(([x, y, z]) => [-x, y, z]), idx === 0 ? 0.23 : 0.19, mat.hoseDark, `FloorPipe_Dark_L_${idx + 1}`, 56, 32, false);
  });

  return group;
}

function buildAnomalyCore(THREE, mat) {
  const group = new THREE.Group();
  group.name = 'Anomaly_Core';
  group.position.set(0, 2.46, 0);

  // 1. Sculpted Jagged Obsidian-Biomechanical Core Mesh
  const coreGeom = new THREE.IcosahedronGeometry(0.64, 4);
  const pos = coreGeom.attributes.position;
  const v = new THREE.Vector3();
  for (let i = 0; i < pos.count; i++) {
    v.fromBufferAttribute(pos, i);
    const dir = v.clone().normalize();
    const n1 = Math.sin(dir.x * 6.8 + dir.y * 4.5) * Math.cos(dir.z * 6.0 - dir.y * 3.4);
    const n2 = Math.sin(dir.x * 13.5 - dir.z * 12.0) * Math.sin(dir.y * 12.5);
    const ridge = Math.abs(Math.sin(dir.x * 9.5 + dir.y * 8.2 + dir.z * 7.2));
    const scale = 0.86 + n1 * 0.2 + n2 * 0.09 + Math.pow(ridge, 3) * 0.22;
    const yBias = dir.y < -0.5 ? 1.15 : 1.0;
    v.copy(dir).multiplyScalar(0.61 * scale);
    v.y *= yBias;
    pos.setXYZ(i, v.x, v.y, v.z);
  }
  coreGeom.computeVertexNormals();
  const coreMesh = new THREE.Mesh(coreGeom, mat.anomalyCore);
  coreMesh.name = 'Anomaly_MainMass';
  coreMesh.castShadow = true;
  group.add(coreMesh);

  // Inner deep-crimson fissure nucleus (partially concealed inside core crevices)
  const innerGlow = new THREE.Mesh(new THREE.IcosahedronGeometry(0.32, 2), mat.emissiveRedPanel);
  innerGlow.name = 'Anomaly_InnerNucleus';
  group.add(innerGlow);

  // 2. 16 Entwined Jagged Tendrils & Dark Plates
  for (let i = 0; i < 16; i++) {
    const theta0 = (i / 16) * Math.PI * 2 + (i % 3) * 0.32;
    const phi0 = -0.9 + ((i * 37) % 100) / 56;
    const pts = [];
    for (let s = 0; s < 5; s++) {
      const t = s / 4;
      const r = 0.46 + Math.sin(t * Math.PI) * 0.32 + (s === 4 ? 0.14 : 0);
      const th = theta0 + t * (1.28 * (i % 2 === 0 ? 1 : -1));
      const ph = phi0 + (t - 0.5) * 0.88;
      pts.push(new THREE.Vector3(
        Math.cos(ph) * Math.cos(th) * r,
        Math.sin(ph) * r * 1.08,
        Math.cos(ph) * Math.sin(th) * r
      ));
    }
    const tCurve = new THREE.CatmullRomCurve3(pts);
    const tGeom = new THREE.TubeGeometry(tCurve, 18, 0.032 + (i % 3) * 0.013, 7, false);
    const tMesh = new THREE.Mesh(tGeom, i % 2 === 0 ? mat.anomalyCore : mat.anomalyTendril);
    tMesh.name = `Anomaly_Tendril_${i + 1}`;
    group.add(tMesh);
  }

  // 3. Suspended Crimson Embers & Dust Motes inside Containment Tank
  const pCount = 340;
  const pPos = new Float32Array(pCount * 3);
  const pCol = new Float32Array(pCount * 3);
  let seed = 90210;
  const rand = () => {
    seed = (seed * 1664525 + 1013904223) >>> 0;
    return seed / 4294967296;
  };
  for (let i = 0; i < pCount; i++) {
    const a = rand() * Math.PI * 2;
    const r = 0.55 + rand() * 1.25;
    const y = (rand() - 0.5) * 2.4;
    pPos[i * 3] = Math.cos(a) * r;
    pPos[i * 3 + 1] = y;
    pPos[i * 3 + 2] = Math.sin(a) * r * 0.78;
    const isRed = rand() > 0.35;
    pCol[i * 3] = isRed ? 1.0 : 0.9;
    pCol[i * 3 + 1] = isRed ? 0.16 : 0.78;
    pCol[i * 3 + 2] = isRed ? 0.14 : 0.8;
  }
  const pGeom = new THREE.BufferGeometry();
  pGeom.setAttribute('position', new THREE.BufferAttribute(pPos, 3));
  pGeom.setAttribute('color', new THREE.BufferAttribute(pCol, 3));
  const pMat = new THREE.PointsMaterial({
    size: 0.028,
    vertexColors: true,
    transparent: true,
    opacity: 0.72,
    blending: THREE.AdditiveBlending,
    depthWrite: false,
  });
  const particles = new THREE.Points(pGeom, pMat);
  particles.name = 'Anomaly_Particle_Field';
  group.add(particles);

  return { group, coreMesh, particles };
}

function buildWallSensorPods(THREE, mat) {
  const group = new THREE.Group();
  group.name = 'Wall_Sensor_Pods';

  // Moody stealth dark mechanical sensor pods in shadowed crimson-backlit wall alcoves
  const positions = [
    { id: 'Pod_L_Outer', x: -3.6, y: 3.18, z: -2.18 },
    { id: 'Pod_L_Inner', x: -2.74, y: 3.18, z: -2.18 },
    { id: 'Pod_R_Inner', x: 2.74, y: 3.18, z: -2.18 },
    { id: 'Pod_R_Outer', x: 3.6, y: 3.18, z: -2.18 },
  ];

  for (const p of positions) {
    const pod = new THREE.Group();
    pod.name = p.id;
    pod.position.set(p.x, p.y, p.z);

    // Shadowed grey/dark wall alcove frame
    addBox(THREE, pod, 0.74, 1.18, 0.3, 0, 0, -0.06, mat.wallDark, 'Pod_Housing');
    // Recessed crimson backlight glow peeking from upper cavity behind pod
    addBox(THREE, pod, 0.56, 0.24, 0.08, 0, 0.4, 0.02, mat.emissiveRedPanel, 'Pod_TopRedGlow');
    // Dark organic-industrial curved pod shroud
    const shroud = addCyl(THREE, pod, 0.24, 0.29, 0.34, 16, 0, -0.08, 0.14, mat.chamberTrim, 'Pod_Body');
    shroud.rotation.x = Math.PI / 2;
    // Matte dark bevel collar (NOT bright cartoon ring!)
    const collar = new THREE.Mesh(new THREE.TorusGeometry(0.16, 0.032, 10, 20), mat.wallDark);
    collar.position.set(0, -0.08, 0.31);
    pod.add(collar);
    // Glossy dark recessed lens + tiny subtle crimson status eye
    const lens = new THREE.Mesh(new THREE.SphereGeometry(0.12, 14, 12), mat.hazmatVisor);
    lens.position.set(0, -0.08, 0.27);
    pod.add(lens);
    const led = new THREE.Mesh(new THREE.SphereGeometry(0.026, 8, 8), mat.emissiveSensorRed);
    led.position.set(0, -0.08, 0.37);
    led.name = 'StatusRing_Light';
    pod.add(led);

    group.add(pod);
  }

  return group;
}

function buildLabEquipment(THREE, mat) {
  const group = new THREE.Group();
  group.name = 'Lab_Equipment';

  const makeBench = (name, x, z, w, h, d) => {
    const b = new THREE.Group();
    b.name = name;
    b.position.set(x, 0, z);
    addBox(THREE, b, w, 0.08, d, 0, h - 0.04, 0, mat.chamberTrim, 'TableTop');
    addBox(THREE, b, w - 0.12, 0.05, d - 0.12, 0, 0.22, 0, mat.wallDark, 'LowerShelf');
    for (const sx of [-1, 1]) {
      for (const sz of [-1, 1]) {
        addBox(THREE, b, 0.08, h - 0.04, 0.08, sx * (w / 2 - 0.08), (h - 0.04) / 2, sz * (d / 2 - 0.08), mat.chamberTrim, 'Leg');
      }
    }
    group.add(b);
    return b;
  };

  // 1. Left Foreground Microscope Bench + Gas Cylinders Underneath (x in [-6.70, -4.80], clear of Hazmat_01 at -7.12!)
  const microBench = makeBench('Microscope_Bench_L', -5.75, 5.15, 1.9, 0.96, 1.04);
  const micro = new THREE.Group();
  micro.name = 'Microscope_Assembly';
  micro.position.set(-0.22, 0.96, 0.02);
  addBox(THREE, micro, 0.44, 0.1, 0.36, 0, 0.05, 0, mat.chamberTrim, 'Micro_Base');
  addBox(THREE, micro, 0.16, 0.64, 0.24, 0.1, 0.36, 0, mat.wallDark, 'Micro_Column');
  addBox(THREE, micro, 0.38, 0.05, 0.32, -0.06, 0.28, 0, mat.crownSteel, 'Micro_Stage');
  const head = addBox(THREE, micro, 0.38, 0.24, 0.24, -0.02, 0.68, 0, mat.chamberTrim, 'Micro_Head');
  head.rotation.z = 0.22;
  const eye = addCyl(THREE, micro, 0.04, 0.045, 0.26, 10, -0.22, 0.74, 0, mat.crownSteel, 'Micro_Eyepiece');
  eye.rotation.z = 1.05;
  microBench.add(micro);
  for (const gx of [-0.55, -0.15]) {
    addCyl(THREE, microBench, 0.16, 0.16, 0.76, 14, gx, 0.42, 0.18, mat.wallDark, 'GasCylinder_Body');
    const cap = new THREE.Mesh(new THREE.SphereGeometry(0.16, 14, 10, 0, Math.PI * 2, 0, Math.PI / 2), mat.chamberTrim);
    cap.position.set(gx, 0.8, 0.18);
    microBench.add(cap);
    addCyl(THREE, microBench, 0.04, 0.04, 0.1, 8, gx, 0.96, 0.18, mat.crownSteel, 'GasCylinder_Valve');
  }
  addBox(THREE, group, 1.35, 1.2, 1.35, -8.15, 0.6, 5.25, mat.wallInset, 'Cabinet_FarLeft');

  // 2. Mid-Left Laptop Terminal Bench
  const lapBench = makeBench('Laptop_Bench_L', -5.05, 2.45, 2.2, 0.84, 0.92);
  addBox(THREE, lapBench, 0.44, 0.03, 0.32, 0.12, 0.86, 0.08, mat.crownSteel, 'Laptop_Base');
  const lapScr = addBox(THREE, lapBench, 0.44, 0.3, 0.025, 0.12, 1.0, -0.09, mat.screen, 'Laptop_Screen');
  lapScr.rotation.x = -0.22;

  // 3. Right Foreground Mechanical Camera / Sensor Rig (distinctive dark silhouette on right!)
  const rig = new THREE.Group();
  rig.name = 'Mechanical_Camera_Rig_R';
  rig.position.set(5.35, 0, 5.2);
  addBox(THREE, rig, 0.98, 0.16, 0.74, 0, 0.08, 0, mat.wallDark, 'Rig_Base');
  addBox(THREE, rig, 0.22, 1.45, 0.22, 0, 0.85, 0, mat.chamberTrim, 'Rig_Column');
  addBox(THREE, rig, 0.9, 0.14, 0.18, -0.38, 1.54, 0, mat.chamberTrim, 'Rig_CrossArm');
  addBox(THREE, rig, 0.16, 0.68, 0.16, -0.75, 1.78, 0, mat.chamberTrim, 'Rig_YokeVertical');
  const camHead = new THREE.Group();
  camHead.position.set(-0.38, 2.05, 0.02);
  camHead.rotation.y = 0.35;
  addBox(THREE, camHead, 0.76, 0.38, 0.34, 0, 0, 0, mat.wallDark, 'Rig_CameraBody');
  const lens = addCyl(THREE, camHead, 0.11, 0.13, 0.4, 14, -0.52, 0, 0, mat.chamberTrim, 'Rig_CameraLens');
  lens.rotation.z = Math.PI / 2;
  addBox(THREE, camHead, 0.28, 0.18, 0.22, 0.18, 0.25, 0, mat.chamberTrim, 'Rig_TopViewfinder');
  rig.add(camHead);
  const redRod = addCyl(THREE, rig, 0.028, 0.028, 1.1, 8, -0.85, 0.58, -0.34, mat.redAccent, 'Rig_RedLeverRod');
  redRod.rotation.z = 0.32;
  group.add(rig);

  // 4. Mid-Right Lab Bench + Canister (z in [1.38, 2.28], leaving clean standing room for Hazmat_06 at z=2.56!)
  const benchR = makeBench('Work_Bench_R', 4.75, 1.83, 2.2, 0.86, 0.9);
  addCyl(THREE, benchR, 0.22, 0.24, 0.42, 16, -0.62, 1.07, 0.05, mat.chamberTrim, 'BenchR_CanisterBase');
  addCyl(THREE, benchR, 0.2, 0.2, 0.08, 16, -0.62, 1.24, 0.05, mat.emissiveRedPanel, 'BenchR_CanisterBand');
  addBox(THREE, benchR, 0.55, 0.28, 0.38, 0.35, 1.0, -0.1, mat.wallInset, 'BenchR_Analyzer');

  // 5. Far-Right Wall Technician Console
  const consoleR = new THREE.Group();
  consoleR.name = 'Technician_Console_R';
  consoleR.position.set(8.22, 0, 4.45);
  addBox(THREE, consoleR, 1.24, 0.96, 3.05, 0, 0.48, 0, mat.wallInset, 'ConsoleR_Cabinet');
  addBox(THREE, consoleR, 1.3, 0.07, 3.1, -0.04, 0.98, 0, mat.chamberTrim, 'ConsoleR_DeskTop');
  const mon1 = addBox(THREE, consoleR, 0.08, 0.48, 0.72, 0.18, 1.32, -0.38, mat.screen, 'ConsoleR_Monitor1');
  mon1.rotation.z = 0.1;
  const mon2 = addBox(THREE, consoleR, 0.08, 0.44, 0.58, 0.2, 1.3, 0.48, mat.screen, 'ConsoleR_Monitor2');
  mon2.rotation.z = 0.1;
  group.add(consoleR);

  return group;
}

// Sculpted organic-silhouette cleanroom hazmat researcher (LatheGeometry coveralls + draped hood!)
function buildHazmatFigure(THREE, mat, cfg) {
  const fig = new THREE.Group();
  fig.name = cfg.id;
  fig.position.set(cfg.pos[0], cfg.pos[1], cfg.pos[2]);
  fig.rotation.y = (cfg.yawDeg * Math.PI) / 180;

  // Natural leg stance with subtle cleanroom coverall taper
  const legProfile = [
    new THREE.Vector2(0.068, 0.0),
    new THREE.Vector2(0.072, 0.18),
    new THREE.Vector2(0.086, 0.42),
    new THREE.Vector2(0.078, 0.52),
    new THREE.Vector2(0.104, 0.78),
    new THREE.Vector2(0.095, 0.9),
  ];
  const legGeom = new THREE.LatheGeometry(legProfile, 12);
  for (const sx of [-0.115, 0.115]) {
    const boot = addBox(THREE, fig, 0.115, 0.1, 0.23, sx, 0.05, 0.03, mat.hazmatGlove, 'Boot');
    boot.rotation.y = sx * 0.4;
    const leg = new THREE.Mesh(legGeom, mat.hazmatSuit);
    leg.position.set(sx, 0.06, 0);
    leg.rotation.z = -sx * 0.18;
    leg.castShadow = true;
    leg.receiveShadow = true;
    leg.name = 'Leg';
    fig.add(leg);
  }

  // Sculpted baggy cleanroom torso + sloped shoulders + seamless neck shroud (LatheGeometry)
  const torso = new THREE.Group();
  torso.position.set(0, 0.9, 0);
  if (cfg.pose === 'lean_bench' || cfg.pose === 'microscope') torso.rotation.x = 0.18;
  else if (cfg.pose === 'terminal') torso.rotation.x = 0.24;

  const torsoProfile = [
    new THREE.Vector2(0.15, 0.0),
    new THREE.Vector2(0.215, 0.1),
    new THREE.Vector2(0.185, 0.22), // cinched waist
    new THREE.Vector2(0.225, 0.36), // chest fold
    new THREE.Vector2(0.242, 0.52), // broad baggy cleanroom upper chest
    new THREE.Vector2(0.205, 0.62), // sloped shoulders
    new THREE.Vector2(0.125, 0.69), // hood collar base
  ];
  const torsoGeom = new THREE.LatheGeometry(torsoProfile, 16);
  const torsoMesh = new THREE.Mesh(torsoGeom, mat.hazmatSuit);
  torsoMesh.scale.set(1.06, 1.0, 0.76); // anatomical width vs depth!
  torsoMesh.castShadow = true;
  torsoMesh.receiveShadow = true;
  torsoMesh.name = 'Coverall_Torso';
  torso.add(torsoMesh);

  // Subtle belt / harness crease at waist
  const belt = new THREE.Mesh(new THREE.TorusGeometry(0.185, 0.016, 8, 20), mat.wallInset);
  belt.rotation.x = Math.PI / 2;
  belt.scale.set(1.05, 0.78, 1.0);
  belt.position.set(0, 0.22, 0);
  torso.add(belt);

  // Sculpted Hooded Head seamlessly joined to collar
  const headGroup = new THREE.Group();
  headGroup.position.set(0, 0.79, 0.015);
  const hoodProfile = [
    new THREE.Vector2(0.135, -0.12),
    new THREE.Vector2(0.125, -0.05),
    new THREE.Vector2(0.132, 0.02),
    new THREE.Vector2(0.126, 0.1),
    new THREE.Vector2(0.085, 0.155),
    new THREE.Vector2(0.012, 0.175),
  ];
  const hoodMesh = new THREE.Mesh(new THREE.LatheGeometry(hoodProfile, 14), mat.hazmatSuit);
  hoodMesh.scale.set(0.96, 1.0, 1.08);
  hoodMesh.castShadow = true;
  hoodMesh.name = 'Hazmat_Hood';
  headGroup.add(hoodMesh);

  // Curved flush visor + twin respirator filter pods
  const visor = new THREE.Mesh(new THREE.SphereGeometry(0.115, 14, 10, -Math.PI * 0.34, Math.PI * 0.68, Math.PI * 0.34, Math.PI * 0.28), mat.hazmatVisor);
  visor.position.set(0, 0.02, 0.032);
  visor.rotation.y = Math.PI / 2;
  headGroup.add(visor);
  for (const sx of [-0.062, 0.062]) {
    const flt = addCyl(THREE, headGroup, 0.028, 0.028, 0.045, 10, sx, -0.048, 0.118, mat.hazmatGlove, 'RespiratorFilter');
    flt.rotation.x = Math.PI / 2;
  }
  torso.add(headGroup);

  // Smooth Tapered Sleeves + Articulated Forearms + Dark Butyl Gloves
  const makeArm = (side, upperRotX, upperRotZ, elbowRotX) => {
    const arm = new THREE.Group();
    arm.position.set(side * 0.23, 0.56, 0);
    arm.rotation.set(upperRotX, 0, upperRotZ);
    const sh = new THREE.Mesh(new THREE.SphereGeometry(0.074, 10, 8), mat.hazmatSuit);
    sh.castShadow = true;
    arm.add(sh);
    addCyl(THREE, arm, 0.068, 0.056, 0.29, 10, 0, -0.145, 0, mat.hazmatSuit, 'UpperArm');
    const elbow = new THREE.Mesh(new THREE.SphereGeometry(0.056, 8, 8), mat.hazmatSuit);
    elbow.position.set(0, -0.29, 0);
    arm.add(elbow);
    const fore = new THREE.Group();
    fore.position.set(0, -0.29, 0);
    fore.rotation.x = elbowRotX;
    addCyl(THREE, fore, 0.055, 0.042, 0.26, 10, 0, -0.13, 0, mat.hazmatSuit, 'Forearm');
    const hand = new THREE.Mesh(new THREE.SphereGeometry(0.046, 8, 8), mat.hazmatGlove);
    hand.scale.set(0.85, 1.2, 0.72);
    hand.position.set(0, -0.28, 0);
    fore.add(hand);
    arm.add(fore);
    torso.add(arm);
  };

  if (cfg.pose === 'observe_raise_right') {
    // Back to camera (facing -Z): character's right arm (-X local = screen right) raised clearly beside shoulder
    makeArm(-1, -1.05, -0.34, -1.18);
    makeArm(1, -0.14, 0.1, -0.32);
  } else if (cfg.pose === 'raise_hand') {
    makeArm(-1, -0.78, -0.16, -1.25);
    makeArm(1, -0.35, 0.12, -0.72);
  } else if (cfg.pose === 'microscope' || cfg.pose === 'console' || cfg.pose === 'terminal') {
    makeArm(-1, -0.64, -0.08, -0.68);
    makeArm(1, -0.64, 0.08, -0.68);
  } else if (cfg.pose === 'lean_bench') {
    makeArm(-1, -0.48, -0.12, -0.55);
    makeArm(1, -0.54, 0.12, -0.62);
  } else {
    makeArm(-1, -0.18, -0.1, -0.5);
    makeArm(1, -0.16, 0.1, -0.44);
  }

  fig.add(torso);
  return fig;
}

function buildHazmatPersonnel(THREE, mat) {
  const group = new THREE.Group();
  group.name = 'Hazmat_Personnel';

  const specs = [
    { id: 'Hazmat_01_MicroscopeL', pos: [-7.12, 0, 5.15], yawDeg: 86, pose: 'microscope' },
    { id: 'Hazmat_02_LaptopL', pos: [-4.95, 0, 1.62], yawDeg: 14, pose: 'terminal' },
    { id: 'Hazmat_03_InnerL', pos: [-2.95, 0, 2.02], yawDeg: 64, pose: 'raise_hand' },
    { id: 'Hazmat_04_HeroForeR', pos: [1.46, 0, 3.92], yawDeg: -168, pose: 'observe_raise_right' },
    { id: 'Hazmat_05_InnerR', pos: [3.15, 0, 1.85], yawDeg: -16, pose: 'stand_watch' },
    { id: 'Hazmat_06_BenchR', pos: [4.95, 0, 2.58], yawDeg: -162, pose: 'lean_bench' },
    { id: 'Hazmat_07_ConsoleR', pos: [7.26, 0, 4.42], yawDeg: 88, pose: 'console' },
  ];

  for (const s of specs) {
    group.add(buildHazmatFigure(THREE, mat, s));
  }
  return group;
}

function buildLightingRig(THREE) {
  const group = new THREE.Group();
  group.name = 'Lighting_Rig';

  // Subtle ambient fill (excluded during glTF export so GLB has zero warnings)
  const hemi = new THREE.HemisphereLight(0xd4e5f7, 0x161215, 0.72);
  hemi.name = 'Light_Hemi_Ambient';
  hemi.userData.excludeFromExport = true;
  group.add(hemi);

  // Main overhead skylight directional light casting crisp shadows on corrugated hoses
  const skyKey = new THREE.DirectionalLight(0xe4f1ff, 2.45);
  skyKey.name = 'Light_Skylight_Key';
  skyKey.position.set(1.2, 9.2, 3.6);
  // Keep target at local (0, 0, -1) and orient light via lookAt for strict glTF 2.0 export compatibility
  skyKey.target.position.set(0, 0, -1);
  skyKey.add(skyKey.target);
  skyKey.lookAt(0, 1.8, 0);
  skyKey.castShadow = true;
  skyKey.shadow.mapSize.set(2048, 2048);
  skyKey.shadow.camera.near = 1;
  skyKey.shadow.camera.far = 24;
  skyKey.shadow.camera.left = -11;
  skyKey.shadow.camera.right = 11;
  skyKey.shadow.camera.top = 11;
  skyKey.shadow.camera.bottom = -11;
  skyKey.shadow.bias = -0.0005;
  group.add(skyKey);

  // Physically-based decay=2 crimson containment lights (deep blood-red hue!)
  const redCore = new THREE.PointLight(0xd80b14, 46, 13.5, 2);
  redCore.name = 'Light_Chamber_RedCore';
  redCore.position.set(0, 3.15, 0.25);
  group.add(redCore);

  const redFrontSpill = new THREE.PointLight(0xb80810, 32, 12.5, 2);
  redFrontSpill.name = 'Light_Chamber_RedSpill';
  redFrontSpill.position.set(0, 1.85, 2.55);
  group.add(redFrontSpill);

  const redRimBack = new THREE.PointLight(0xe6121a, 34, 9.0, 2);
  redRimBack.name = 'Light_Chamber_RedRimBack';
  redRimBack.position.set(0, 2.5, -1.25);
  group.add(redRimBack);

  // Left Wall Crimson Recessed Observation Bay Spill
  const leftRedBay = new THREE.PointLight(0xc9101a, 34, 11.5, 2);
  leftRedBay.name = 'Light_LeftWall_RedBay';
  leftRedBay.position.set(-7.4, 3.8, 5.2);
  group.add(leftRedBay);

  // Right Wall Clinical Cold-White Fluorescent Light
  const rightFluorescent = new THREE.PointLight(0xe8f5ff, 44, 12.5, 2);
  rightFluorescent.name = 'Light_RightWall_Fluorescent';
  rightFluorescent.position.set(7.4, 3.1, 4.7);
  group.add(rightFluorescent);

  // Cool overhead rim highlight specifically illuminating the sweeping white ceiling hoses
  const ceilingBounce = new THREE.PointLight(0xdcecff, 38, 15.0, 2);
  ceilingBounce.name = 'Light_Ceiling_HoseFill';
  ceilingBounce.position.set(0, 6.75, 2.8);
  group.add(ceilingBounce);

  // Soft foreground fill for hazmat silhouettes & dark floor hoses
  const fgFill = new THREE.PointLight(0xb8cee3, 24, 15.0, 2);
  fgFill.name = 'Light_Foreground_Fill';
  fgFill.position.set(0.4, 3.5, 9.2);
  group.add(fgFill);

  // Exterior airlock vestibule worklight so Beat-1 closed-door shot has atmospheric steel silhouette
  const vestibuleLight = new THREE.PointLight(0xcbe2f6, 18, 9.5, 2);
  vestibuleLight.name = 'Light_Airlock_Vestibule';
  vestibuleLight.position.set(0, 4.0, 15.3);
  group.add(vestibuleLight);

  return {
    group,
    lights: { hemi, skyKey, redCore, redFrontSpill, redRimBack, leftRedBay, rightFluorescent, ceilingBounce, fgFill, vestibuleLight },
  };
}

export function buildScpSlScene(THREE) {
  const scene = new THREE.Scene();
  scene.name = 'SCP_SL_Containment_Room';
  scene.background = new THREE.Color(0x090b0f);
  scene.fog = new THREE.FogExp2(0x0e1117, 0.026);

  const textures = createProceduralTextures(THREE);
  const materials = createMaterials(THREE, textures);

  const { group: roomShell, doorLeft, doorRight } = buildRoomShell(THREE, materials);
  const containmentChamber = buildContainmentChamber(THREE, materials);
  const conduitNetwork = buildConduitNetwork(THREE, materials);
  const { group: anomalyCore, coreMesh, particles } = buildAnomalyCore(THREE, materials);
  const wallSensorPods = buildWallSensorPods(THREE, materials);
  const labEquipment = buildLabEquipment(THREE, materials);
  const hazmatPersonnel = buildHazmatPersonnel(THREE, materials);
  const { group: lightingGroup, lights } = buildLightingRig(THREE);

  scene.add(
    roomShell,
    containmentChamber,
    conduitNetwork,
    anomalyCore,
    wallSensorPods,
    labEquipment,
    hazmatPersonnel,
    lightingGroup
  );

  let meshCount = 0;
  let triCount = 0;
  scene.traverse((obj) => {
    if (obj.isMesh && obj.geometry) {
      meshCount++;
      const g = obj.geometry;
      triCount += g.index ? g.index.count / 3 : g.attributes.position.count / 3;
    }
  });

  const rig = {
    doorLeft,
    doorRight,
    anomalyCore,
    coreMesh,
    particles,
    lights,
    materials,
    setDoorOpen(t) {
      const clamped = Math.max(0, Math.min(1, t));
      doorLeft.position.x = -0.86 - clamped * 1.69;
      doorRight.position.x = 0.86 + clamped * 1.69;
    },
    setCrimsonIntensity(t) {
      const k = Math.max(0, Math.min(1.5, t));
      lights.redCore.intensity = 46 * k;
      lights.redFrontSpill.intensity = 32 * k;
      lights.redRimBack.intensity = 34 * k;
      lights.leftRedBay.intensity = 34 * k;
      materials.emissiveRedBright.emissiveIntensity = 0.25 + 2.75 * k;
      materials.emissiveRedPanel.emissiveIntensity = 0.15 + 1.85 * k;
    },
    setWhiteLightIntensity(t) {
      const k = Math.max(0, Math.min(1.5, t));
      lights.skyKey.intensity = 2.45 * k;
      lights.rightFluorescent.intensity = 44 * k;
      lights.ceilingBounce.intensity = 38 * k;
      lights.fgFill.intensity = 24 * k;
      lights.hemi.intensity = 0.72 * k;
      materials.emissiveSkylight.emissiveIntensity = 0.2 + 2.4 * k;
      materials.emissiveWhite.emissiveIntensity = 0.2 + 3.0 * k;
    },
    updateIdle(elapsedSec) {
      anomalyCore.position.y = 2.46 + Math.sin(elapsedSec * 1.35) * 0.055;
      coreMesh.rotation.y = elapsedSec * 0.22;
      coreMesh.rotation.x = Math.sin(elapsedSec * 0.7) * 0.08;
      particles.rotation.y = -elapsedSec * 0.09;
    },
  };

  const layers = {
    Room_Shell: roomShell,
    Containment_Chamber: containmentChamber,
    Conduit_Network: conduitNetwork,
    Anomaly_Core: anomalyCore,
    Wall_Sensor_Pods: wallSensorPods,
    Lab_Equipment: labEquipment,
    Hazmat_Personnel: hazmatPersonnel,
  };

  return {
    scene,
    rig,
    layers,
    materials,
    stats: { meshCount, triCount: Math.round(triCount) },
    cameraPresets: CAMERA_PRESETS,
  };
}
