// Sculpt detailed, grounded, UV-mapped 3D Normandy beachfront props & terrain into Unity .bytes format.
// Right-handed Y-up; BeachScenery.LoadModelFromBytes flips Z and triangle winding on import.
const T = require('../Web/three.min.js');
const fs = require('fs');
const path = require('path');

const root = path.resolve(__dirname, '../Runner/Assets/Resources/Front');
const V = (x, y, z) => new T.Vector3(x, y, z);
const { sin, cos, PI, abs, max, min, sqrt } = Math;

const MAPS = ['plain', 'weave', 'post', 'wood', 'earth', 'brick', 'concrete', 'sandmud', 'rust'];

let seed = 1337;
const rand = () => ((seed = Math.imul(1664525, seed) + 1013904223 >>> 0) / 4294967296);
const jit = a => a * (2 * rand() - 1);

function add(parent, geo, color, texture = 'plain') {
  if (!geo.attributes.normal) geo.computeVertexNormals();
  if (!geo.attributes.uv) {
    const n = geo.attributes.position.count;
    geo.setAttribute('uv', new T.Float32BufferAttribute(new Float32Array(n * 2), 2));
  }
  const obj = new T.Object3D();
  obj.geometry = geo;
  obj.color = color;
  obj.texture = texture;
  parent.add(obj);
  return obj;
}

function group(parent, x = 0, y = 0, z = 0) {
  const g = new T.Group();
  g.position.set(x, y, z);
  parent.add(g);
  return g;
}

function rbox(parent, c, x, y, z, w, h, d, r = 0.025, tex = 'plain', seg = 2, uvScale = 1.0) {
  const geo = new T.BoxGeometry(1, 1, 1, seg * 2 + 1, seg * 2 + 1, seg * 2 + 1);
  const p = geo.attributes.position;
  const n = geo.attributes.normal;
  const uv = geo.attributes.uv;
  const rad = min(r, w * 0.45, h * 0.45, d * 0.45);
  const inner = V(w / 2 - rad, h / 2 - rad, d / 2 - rad);
  for (let i = 0; i < p.count; i++) {
    const pt = V(p.getX(i) * w, p.getY(i) * h, p.getZ(i) * d);
    const core = pt.clone().clamp(inner.clone().negate(), inner);
    const delta = pt.clone().sub(core);
    if (delta.lengthSq() > 1e-8) delta.setLength(rad);
    const out = core.add(delta);
    p.setXYZ(i, out.x, out.y, out.z);
    const ax = abs(n.getX(i)), ay = abs(n.getY(i)), az = abs(n.getZ(i));
    if (ay >= ax && ay >= az) uv.setXY(i, (out.x + w * 0.5) * uvScale, (out.z + d * 0.5) * uvScale);
    else if (ax >= az) uv.setXY(i, (out.z + d * 0.5) * uvScale, (out.y + h * 0.5) * uvScale);
    else uv.setXY(i, (out.x + w * 0.5) * uvScale, (out.y + h * 0.5) * uvScale);
  }
  geo.computeVertexNormals();
  const obj = add(parent, geo, c, tex);
  obj.position.set(x, y, z);
  return obj;
}

// Plump, tightly compressed rectangular-cushion sandbag with flat contact faces so stacked rows have ZERO gaps!
function sandbag(parent, x, y, z, yaw = 0, w = 0.56, h = 0.21, d = 0.36, shade = 0xd8ccb4) {
  const geo = new T.BoxGeometry(1, 1, 1, 8, 4, 5);
  const p = geo.attributes.position;
  const uv = geo.attributes.uv;
  const s = jit(10);
  for (let i = 0; i < p.count; i++) {
    const px = p.getX(i) * 2; // -1..1
    const py = p.getY(i) * 2; // -1..1
    const pz = p.getZ(i) * 2; // -1..1
    // Squarish slumped pillow: fuller shoulders than a sphere so adjacent bags seal tightly!
    const ex = Math.abs(px), ey = Math.abs(py), ez = Math.abs(pz);
    const cornerRound = Math.max(0.0, ex * ex + ey * ey * 0.6 + ez * ez * 0.55 - 0.85);
    const shrink = 1.0 / (1.0 + cornerRound * 0.42);
    const sag = -0.025 * (1.0 - ex * ex) * (py > 0 ? 1 : 0);
    const bulge = 1.0 + 0.10 * (1.0 - ey * ey);
    const crease = (sin(px * 6.5 + s) * 0.022 + cos(pz * 5.0 - s) * 0.018) * (1.0 - ex * 0.5);
    const xOut = px * w * 0.52 * shrink * (0.98 + (1.0 - ez * ez) * 0.06);
    const yOut = (py * h * 0.54 * (py < 0 ? 0.96 : 1.04) * shrink) + sag + crease * 0.45;
    const zOut = pz * d * 0.52 * bulge * shrink + crease * 0.35;
    p.setXYZ(i, xOut, yOut, zOut);
    uv.setXY(i, (xOut + w * 0.5) * 2.2, (zOut + d * 0.5) * 2.2 + py * 0.25);
  }
  geo.computeVertexNormals();
  const obj = add(parent, geo, shade, 'weave');
  obj.position.set(x, y, z);
  obj.rotation.set(jit(0.025), yaw, jit(0.025));
  return obj;
}

function cyl(parent, c, x, y, z, rTop, rBot, h, seg = 10, tex = 'plain') {
  const geo = new T.CylinderGeometry(rTop, rBot, h, seg);
  const obj = add(parent, geo, c, tex);
  obj.position.set(x, y, z);
  return obj;
}

function beam(parent, c, A, B, r, tex = 'rust', rTop = r, seg = 8) {
  const a = V(...A), b = V(...B);
  const dir = b.clone().sub(a);
  const len = dir.length();
  const obj = cyl(parent, c, 0, 0, 0, rTop, r, len, seg, tex);
  obj.position.copy(a).lerp(b, 0.5);
  obj.quaternion.setFromUnitVectors(V(0, 1, 0), dir.normalize());
  return obj;
}

function buildRunningBondWall(parent, heights, startX, stepX, zCenter, thickness, includeBasePlinth = true) {
  const brickW = 0.25, brickH = 0.092;
  const mortarCol = 0x8e8378;
  const cols = heights.length;
  const totalW = cols * stepX;

  if (includeBasePlinth) {
    rbox(parent, 0x999ea2, startX + totalW * 0.5 - stepX * 0.5, 0.08, zCenter, totalW + 0.28, 0.16, thickness + 0.14, 0.02, 'concrete', 2, 0.55);
  }

  for (let i = 0; i < cols; i++) {
    const ch = heights[i] - 0.11;
    if (ch > 0.08) {
      rbox(parent, mortarCol, startX + i * stepX, 0.14 + ch * 0.5, zCenter, stepX + 0.02, ch, thickness * 0.72, 0.015, 'concrete', 1, 0.8);
    }
  }

  const maxH = Math.max(...heights);
  const rows = Math.floor(maxH / brickH);
  for (let r = 0; r < rows; r++) {
    const y = 0.16 + r * brickH + brickH * 0.5;
    const offset = (r % 2) * (brickW * 0.5);
    const xMin = startX - stepX * 0.5;
    const xMax = startX + (cols - 0.5) * stepX;
    for (let x = xMin + brickW * 0.5 - offset; x < xMax; x += brickW + 0.012) {
      const ci = Math.min(cols - 1, max(0, Math.round((x - startX) / stepX)));
      const localTop = heights[ci];
      if (y > localTop) continue;
      const nearTop = y > localTop - brickH * 1.65;
      if (nearTop && rand() < 0.24) continue;
      const bw = nearTop && rand() < 0.4 ? brickW * (0.48 + rand() * 0.35) : brickW;
      const tintChoice = [0xf2ded6, 0xdfc4b9, 0xccb0a4, 0xe8d0c4][Math.floor(rand() * 4)];
      const bz = zCenter + (nearTop ? jit(0.018) : jit(0.006));
      const b = rbox(parent, tintChoice, x + jit(0.006), y, bz, bw, brickH - 0.012, thickness + jit(0.014), 0.012, 'brick', 1, 1.35);
      if (nearTop) b.rotation.set(jit(0.06), jit(0.09), jit(0.08));
    }
  }
}

// 1. Player's wide damaged red-brick cover wall (~4.9m wide)
function buildPlayerBrickWall(g) {
  const heights = [1.86, 1.74, 1.44, 1.14, 0.98, 1.06, 1.24, 1.00, 0.90, 1.12, 1.40, 1.56, 1.10, 0.84];
  buildRunningBondWall(g, heights, -2.28, 0.34, 0, 0.34, true);
  rbox(g, 0xead4ca, -2.46, 0.94, 0.52, 0.42, 1.88, 0.92, 0.035, 'brick', 2, 0.9);
  rbox(g, 0xdfc6ba, 2.26, 0.52, 0.38, 0.36, 1.04, 0.66, 0.03, 'brick', 2, 0.9);
  for (let i = 0; i < 20; i++) {
    const bx = -2.2 + rand() * 4.8;
    const bz = -0.35 - rand() * 1.9;
    const b = rbox(g, rand() < 0.7 ? 0xd8b8ab : 0x9aa0a4, bx, 0.048, bz, 0.14 + rand() * 0.12, 0.075 + rand() * 0.03, 0.10 + rand() * 0.05, 0.012, rand() < 0.7 ? 'brick' : 'concrete', 1, 1.4);
    b.rotation.set(jit(0.18), rand() * PI * 2, jit(0.15));
  }
}

// 2. Enemy 2's jagged red-brick cover wall + compact seated sandbags
function buildEnemyBrickWall(g) {
  const heights = [1.66, 1.60, 1.44, 1.16, 0.96, 0.78];
  buildRunningBondWall(g, heights, -0.85, 0.34, 0, 0.34, true);
  const bagCols = [0xd4c8ae, 0xc4b79c, 0xcbbfa4];
  for (let tier = 0; tier < 3; tier++) {
    const y = 0.08 + tier * 0.15;
    for (let i = 0; i < 2; i++) {
      sandbag(g, 0.94 + i * 0.42 + (tier % 2) * 0.06, y, -0.02 + jit(0.02), jit(0.06), 0.54, 0.21, 0.36, bagCols[(i + tier) % 3]);
    }
  }
  for (let i = 0; i < 8; i++) {
    const b = rbox(g, 0xd8bab0, -0.7 + rand() * 2.1, 0.046, -0.35 - rand() * 0.9, 0.18, 0.08, 0.11, 0.012, 'brick', 1, 1.3);
    b.rotation.set(jit(0.12), rand() * PI * 2, jit(0.12));
  }
}

// Detailed pintle / tripod heavy machine gun with gun shield, cooling shroud, belt feed, and iron sights
function mgGun(parent, x, y, z, yaw, withTripod = true, tripodDrop = 0.34) {
  const m = group(parent, x, y, z);
  m.rotation.y = yaw;
  const gunSteel = 0x565e66;
  const gunDark = 0x3b4147;
  const gunTrim = 0x6b747d;

  // Receiver body, chamfered feed cover & charging handle
  rbox(m, gunSteel, 0, 0.12, 0, 0.14, 0.16, 0.58, 0.02, 'rust', 2, 1.5);
  rbox(m, gunDark, 0, 0.21, -0.02, 0.10, 0.045, 0.38, 0.01, 'rust', 1, 1.5);
  rbox(m, gunTrim, 0.085, 0.14, 0.04, 0.05, 0.035, 0.08, 0.006, 'plain', 1, 1.0); // charging handle
  // Flip-up rear & front iron sights
  rbox(m, gunDark, 0, 0.26, 0.16, 0.05, 0.08, 0.025, 0.004, 'plain', 1, 1.0);
  rbox(m, gunDark, 0, 0.20, -0.78, 0.03, 0.08, 0.025, 0.004, 'plain', 1, 1.0);

  // Sloped armored MG gun shield (adds awesome silhouette depth!)
  if (withTripod) {
    const sh = rbox(m, 0x4b5359, 0, 0.20, -0.26, 0.44, 0.32, 0.032, 0.008, 'rust', 1, 1.2);
    sh.rotation.x = -0.18;
    // Small aiming cutout framing plates
    rbox(m, 0x3e454b, -0.18, 0.30, -0.28, 0.12, 0.12, 0.03, 0.006, 'rust', 1, 1.2);
    rbox(m, 0x3e454b, 0.18, 0.30, -0.28, 0.12, 0.12, 0.03, 0.006, 'rust', 1, 1.2);
  }

  // Perforated-look barrel cooling jacket with brass collar rings
  cyl(m, gunSteel, 0, 0.13, -0.46, 0.046, 0.048, 0.46, 14, 'rust').rotation.x = PI / 2;
  for (let i = 0; i < 6; i++) {
    cyl(m, 0x26292d, 0, 0.13, -0.29 - i * 0.068, 0.053, 0.053, 0.018, 12, 'plain').rotation.x = PI / 2;
  }
  // Tapered heavy barrel & conical flash hider
  cyl(m, gunTrim, 0, 0.13, -0.80, 0.020, 0.026, 0.30, 10, 'rust').rotation.x = PI / 2;
  cyl(m, gunDark, 0, 0.13, -0.97, 0.040, 0.022, 0.10, 12, 'plain').rotation.x = PI / 2;

  // Olive ammo can + draped brass cartridge belt (individual bullet links!)
  rbox(m, 0x525c48, 0.17, 0.04, -0.02, 0.15, 0.21, 0.26, 0.016, 'rust', 1, 1.2);
  rbox(m, 0x3a4233, 0.17, 0.15, -0.02, 0.16, 0.025, 0.27, 0.006, 'plain', 1, 1.0);
  for (let k = 0; k < 6; k++) {
    const t = k / 5;
    const bx = 0.06 + t * 0.11;
    const by = 0.145 - Math.sin(t * PI) * 0.03 - t * 0.02;
    const br = cyl(m, 0xc8a246, bx, by, -0.02, 0.009, 0.009, 0.075, 6, 'plain');
    br.rotation.x = PI / 2;
    br.rotation.z = -t * 0.5;
  }

  // Rear spade grips & wooden grip cheeks
  cyl(m, 0x26282a, -0.065, 0.12, 0.35, 0.015, 0.015, 0.14, 8, 'plain');
  cyl(m, 0x26282a, 0.065, 0.12, 0.35, 0.015, 0.015, 0.14, 8, 'plain');
  rbox(m, 0x6b4f38, 0, 0.12, 0.30, 0.15, 0.045, 0.085, 0.01, 'wood', 1, 1.2);

  if (withTripod) {
    // Sturdy pintle cradle + traversing bar
    cyl(m, gunDark, 0, -0.01, 0.02, 0.048, 0.062, 0.22, 10, 'rust');
    beam(m, gunDark, [0, -0.06, 0.02], [-0.30, -tripodDrop, 0.30], 0.026, 'rust', 0.022);
    beam(m, gunDark, [0, -0.06, 0.02], [0.30, -tripodDrop, 0.30], 0.026, 'rust', 0.022);
    beam(m, gunDark, [0, -0.06, 0.02], [0, -tripodDrop, -0.40], 0.026, 'rust', 0.022);
    // Heavy buried foot spades (sink slightly into top sandbag tier!)
    rbox(m, 0x2b2e31, -0.30, -tripodDrop, 0.30, 0.10, 0.05, 0.12, 0.008, 'rust', 1, 1.0);
    rbox(m, 0x2b2e31, 0.30, -tripodDrop, 0.30, 0.10, 0.05, 0.12, 0.008, 'rust', 1, 1.0);
    rbox(m, 0x2b2e31, 0, -tripodDrop, -0.40, 0.10, 0.05, 0.12, 0.008, 'rust', 1, 1.0);
  } else {
    // Solid bolted roof pedestal mount
    cyl(m, gunDark, 0, -0.10, 0.02, 0.048, 0.075, 0.38, 10, 'rust');
    cyl(m, 0x32363a, 0, -0.28, 0.02, 0.17, 0.19, 0.07, 12, 'rust');
  }
}

// 3. Atlantic-Wall sculpted concrete bunker — open firing window on right embrasure + armored ball mantlet on left!
function buildBunker(g) {
  // Lower heavy concrete base: left bay under cannon + thin front window sill + real open interior floor + right bay!
  rbox(g, 0xe8edf2, -2.28, 0.92, 0, 2.35, 1.88, 3.85, 0.22, 'concrete', 2, 0.42);
  rbox(g, 0xe6ebef, -0.10, 0.52, 1.30, 2.25, 1.04, 0.85, 0.16, 'concrete', 2, 0.42); // thin front parapet sill (top y=1.04)
  rbox(g, 0xcad0d6, -0.10, 0.09, 0.20, 2.25, 0.18, 1.65, 0.04, 'concrete', 1, 0.50); // real interior standing floor (top y=0.18)
  rbox(g, 0xe2e7ec, 2.40, 1.50, -0.15, 3.45, 3.04, 4.15, 0.28, 'concrete', 3, 0.42);

  rbox(g, 0xe4e9ee, -2.96, 2.22, 0.12, 1.00, 1.14, 3.65, 0.18, 'concrete', 2, 0.45);
  rbox(g, 0xe4e9ee, 1.08, 2.22, 0.12, 0.92, 1.14, 3.65, 0.18, 'concrete', 2, 0.45); // thinner right pillar pushed outward!
  // Deep interior back wall behind the open firing bay (leaves 1.9m deep room inside!)
  rbox(g, 0x2b2520, -1.00, 2.10, -0.62, 3.45, 1.42, 0.55, 0.05, 'concrete', 1, 0.6);

  // Overhanging rounded concrete roof slabs
  rbox(g, 0xedf1f5, -1.00, 2.98, 0.04, 4.98, 0.80, 4.12, 0.26, 'concrete', 3, 0.42);
  rbox(g, 0xe8edf2, -0.95, 3.50, 0.02, 4.32, 0.36, 3.48, 0.16, 'concrete', 2, 0.42);
  rbox(g, 0xedf1f5, 2.25, 3.36, -0.15, 3.96, 0.62, 4.38, 0.24, 'concrete', 3, 0.42);
  rbox(g, 0xe8edf2, 2.25, 3.76, -0.15, 3.28, 0.30, 3.72, 0.14, 'concrete', 2, 0.42);

  // Smooth beveled firing cheeks framing the wide open window
  rbox(g, 0xd4d9de, -2.30, 2.16, 1.72, 0.28, 0.92, 0.52, 0.08, 'concrete', 2, 0.7).rotation.y = 0.22;
  rbox(g, 0xd4d9de, 0.54, 2.16, 1.72, 0.28, 0.92, 0.52, 0.08, 'concrete', 2, 0.7).rotation.y = -0.22;

  // Bolted steel embrasure shutters
  rbox(g, 0x4b5157, -2.65, 2.16, 1.94, 0.36, 0.82, 0.09, 0.02, 'rust', 1, 1.1);
  rbox(g, 0x4b5157, 0.58, 2.16, 1.94, 0.36, 0.82, 0.09, 0.02, 'rust', 1, 1.1);

  // SOLID armored casemate gun mount on left side of embrasure: bolted shield + lighter gunmetal ball mantlet + level cannon!
  const mount = group(g, -1.66, 2.12, 1.72);
  rbox(mount, 0x4b5258, 0, -0.26, -0.14, 0.74, 0.48, 0.58, 0.02, 'rust', 1, 1.2); // concrete/steel pedestal
  rbox(mount, 0x626b73, 0, 0.02, 0.0, 0.84, 0.64, 0.16, 0.02, 'rust', 1, 1.1);    // lighter weathered steel embrasure plate
  const mantlet = add(mount, new T.SphereGeometry(0.25, 16, 12), 0x586169, 'rust');
  mantlet.position.set(0, 0.02, 0.08);
  const collar = cyl(mount, 0x6e7780, 0, 0.02, 0.30, 0.095, 0.125, 0.28, 12, 'rust');
  collar.rotation.x = PI / 2;
  const gunBarrel = cyl(mount, 0x5c646c, 0, 0.02, 0.84, 0.046, 0.062, 1.10, 12, 'rust');
  gunBarrel.rotation.x = PI / 2;
  const muzzleBrake = cyl(mount, 0x42484e, 0, 0.02, 1.42, 0.070, 0.056, 0.18, 12, 'plain');
  muzzleBrake.rotation.x = PI / 2;

  // Exposed rusted rebar rods sticking out of chipped roof corner
  for (let i = 0; i < 4; i++) {
    beam(g, 0x5c3e2c, [-3.30, 2.90 + i * 0.13, 1.50], [-3.82, 2.86 + i * 0.16, 1.66 + (i % 2) * 0.12], 0.015, 'rust', 0.012, 6);
  }

  // Dark recessed doorway alcove on right bay
  rbox(g, 0x161617, 1.98, 1.02, 1.90, 1.05, 1.96, 0.28, 0.04, 'plain', 1, 1.0);
  rbox(g, 0xd4d9de, 1.98, 2.08, 1.98, 1.32, 0.20, 0.32, 0.04, 'concrete', 1, 0.6);

  // Subtle interior lantern glow strip tucked low on the back wall (leaves window completely open!)
  rbox(g, 0xffa63e, -0.25, 2.38, -0.02, 1.25, 0.14, 0.05, 0.02, 'plain', 1, 1.0);

  // Tightly compacted front skirt sandbags
  const bagCols = [0xd6cab2, 0xc6b99f, 0xcec1a8];
  for (let i = 0; i < 6; i++) {
    sandbag(g, -2.55 + i * 0.44, 0.09, 2.04 + jit(0.02), jit(0.07), 0.56, 0.22, 0.38, bagCols[i % 3]);
    if (i < 5) sandbag(g, -2.33 + i * 0.44, 0.24, 2.02 + jit(0.02), jit(0.06), 0.54, 0.21, 0.36, bagCols[(i + 1) % 3]);
  }

  // Roof AA/MG mounts anchored solidly into the concrete top slab
  mgGun(g, -0.95, 3.84, 0.72, -0.24, false);
  mgGun(g, 2.35, 4.08, 0.65, -0.35, false);
}

// 4. Compact zero-gap curved 5-tier sandbag fighting nest + ammo crate
function buildSandbagNest(g) {
  const bagCols = [0xd6cab2, 0xc2b59a, 0xcbbea4, 0xcdc0a6];
  // Solid recessed inner earth/burlap fill core so ZERO sky/background ever peeks between seams!
  for (let i = 0; i < 4; i++) {
    const cx = -0.78 + i * 0.52;
    const cz = -abs(i - 1.5) * 0.10;
    rbox(g, 0x5c5342, cx, 0.38, cz, 0.58, 0.68, 0.24, 0.04, 'weave', 1, 1.6);
  }
  for (let tier = 0; tier < 5; tier++) {
    const y = 0.09 + tier * 0.155;
    const count = 6;
    for (let i = 0; i < count; i++) {
      const stagger = (tier % 2) * 0.14 - 0.07;
      const bx = -1.04 + i * 0.415 + stagger;
      const bz = -abs(bx) * 0.14 + jit(0.014);
      sandbag(g, bx, y, bz, bx * 0.18 + jit(0.04), 0.54, 0.22, 0.38, bagCols[(i + tier) % 4]);
    }
  }
  // Timber reinforcing stakes driven tight against the ends
  cyl(g, 0x6e513b, -1.32, 0.46, -0.18, 0.042, 0.05, 0.96, 8, 'post');
  cyl(g, 0x6e513b, 1.24, 0.46, -0.18, 0.042, 0.05, 0.96, 8, 'post');
  // Slatted wooden ammo crate
  const crate = group(g, 1.44, 0.24, 0.18);
  crate.rotation.y = 0.32;
  rbox(crate, 0xcab492, 0, 0, 0, 0.72, 0.48, 0.46, 0.018, 'wood', 2, 1.1);
  rbox(crate, 0x454a4f, 0, 0.24, 0, 0.74, 0.03, 0.48, 0.008, 'rust', 1, 1.0);
  rbox(crate, 0x454a4f, -0.33, 0, 0, 0.06, 0.50, 0.48, 0.008, 'rust', 1, 1.0);
  rbox(crate, 0x454a4f, 0.33, 0, 0, 0.06, 0.50, 0.48, 0.008, 'rust', 1, 1.0);
}

// 5. Compact curved sandbag MG pit + tripod heavy MG seated FLUSH into the top bags!
function buildMgPit(g) {
  const bagCols = [0xd6cab2, 0xc4b79d, 0xcdc1a7, 0xbdb096];
  // Solid recessed curved earthen parapet backing (tucked cleanly inside sandbags so zero edge pokes out!)
  for (let i = 0; i < 8; i++) {
    const t = (i / 7) * 1.15 - 0.15;
    const ang = t * PI * 0.78;
    const r = 1.22;
    const seg = rbox(g, 0x574e3d, cos(ang) * r - 0.25, 0.36, sin(ang) * r * 0.78, 0.42, 0.64, 0.16, 0.04, 'weave', 1, 1.4);
    seg.rotation.y = -ang + PI / 2;
  }
  // Tightly overlapped 5-tier curved sandbags (0.155m step with 0.22m plump bags -> sealed!)
  for (let tier = 0; tier < 5; tier++) {
    const count = 9;
    const y = 0.09 + tier * 0.155;
    for (let i = 0; i < count; i++) {
      const t = (i / (count - 1)) * 1.18 - 0.16;
      const ang = t * PI * 0.78 + (tier % 2) * 0.08;
      const r = 1.24;
      const px = cos(ang) * r - 0.25;
      const pz = sin(ang) * r * 0.78;
      sandbag(g, px, y, pz, -ang + PI / 2, 0.58, 0.23, 0.40, bagCols[(i + tier) % 4]);
    }
  }
  // Compact 3-bag tripod support pedestal + low slatted wooden duckboard inside pit (replaces giant dark cube!)
  sandbag(g, -0.22, 0.09, 0.48, 0.0, 0.58, 0.22, 0.42, 0xc4b79d);
  sandbag(g, -0.22, 0.25, 0.48, 0.12, 0.56, 0.22, 0.40, 0xd6cab2);
  sandbag(g, -0.22, 0.41, 0.48, -0.08, 0.54, 0.22, 0.38, 0xcdc1a7);
  rbox(g, 0x6b5139, -0.22, 0.03, -0.18, 0.95, 0.06, 0.85, 0.01, 'wood', 1, 1.2);
  // MG tripod seated FLUSH onto the sandbag parapet, barrel & gun shield pointing OUT over the sandbags!
  mgGun(g, -0.22, 0.94, 0.48, PI + 0.15, true, 0.40);
}

// 6. True steel I-beam Czech hedgehog with bolted gusset center plate
function buildHedgehog(g) {
  const mkBeam = (rx, ry, rz) => {
    const b = group(g, 0, 0, 0);
    b.rotation.set(rx, ry, rz);
    rbox(b, 0x76675c, 0, 0, 0, 0.036, 1.98, 0.14, 0.008, 'rust', 1, 1.0);
    rbox(b, 0x827164, -0.062, 0, 0, 0.026, 1.98, 0.15, 0.008, 'rust', 1, 1.0);
    rbox(b, 0x827164, 0.062, 0, 0, 0.026, 1.98, 0.15, 0.008, 'rust', 1, 1.0);
  };
  mkBeam(0.61, 0, 0.78);
  mkBeam(-0.61, 0, -0.78);
  mkBeam(0.78, PI / 2, 0);
  rbox(g, 0x5c524a, 0, 0, 0, 0.34, 0.34, 0.28, 0.02, 'rust', 1, 1.2);
  for (const sx of [-0.09, 0.09]) for (const sy of [-0.09, 0.09]) {
    cyl(g, 0x3b3734, sx, sy, 0.15, 0.022, 0.022, 0.03, 6, 'plain').rotation.x = PI / 2;
  }
}

// 7. Cross-braced X-pickets sunk into mud + 3 tangled overlapping concertina coils with barbs!
function buildBarbedWire(g) {
  const stakes = [[-1.38, 0], [0, -0.10], [1.38, 0.08]];
  for (let i = 0; i < stakes.length; i++) {
    const [sx, sz] = stakes[i];
    // Angled X-frame wooden/steel anti-wire trestles buried -0.08m into the beach
    beam(g, 0x4b3c31, [sx - 0.18, -0.08, sz - 0.36], [sx + 0.08, 0.96, sz + 0.28], 0.030, 'wood', 0.024);
    beam(g, 0x46382e, [sx + 0.18, -0.08, sz + 0.36], [sx - 0.08, 0.92, sz - 0.28], 0.030, 'wood', 0.024);
    // Horizontal brace wire near base
    cyl(g, 0x383330, sx, 0.42, sz, 0.022, 0.022, 0.14, 6, 'rust');
  }
  // 3 tangled overlapping irregular concertina coils at varied radii/tilts + barb spikes
  for (let c = 0; c < 3; c++) {
    const pts = [];
    const loops = 9 + c * 2;
    const steps = 84;
    const rBase = 0.22 + c * 0.065;
    const yOff = c === 2 ? 0.62 : 0.38 + c * 0.10;
    const zOff = (c - 1) * 0.14;
    for (let i = 0; i <= steps; i++) {
      const t = i / steps;
      const x = -1.46 + t * 2.92 + sin(t * 21 + c * 2.3) * 0.05;
      const a = t * loops * PI * 2 + c * 1.4;
      const r = rBase + sin(t * 17 + c) * 0.065 + cos(t * 31) * 0.03;
      const sag = -sin(t * PI) * (0.09 + c * 0.02);
      const px = x;
      const py = max(0.05, yOff + sag + sin(a) * r * (0.85 + c * 0.08));
      const pz = zOff + cos(a) * r * 0.92;
      pts.push(V(px, py, pz));
      // Small diagonal sharp steel barb cross-ticks every few coil segments
      if (i > 2 && i < steps - 2 && i % 7 === (c * 2)) {
        const b1 = beam(g, 0x2c2826, [px - 0.03, py - 0.03, pz - 0.02], [px + 0.03, py + 0.03, pz + 0.02], 0.008, 'rust', 0.004, 4);
      }
    }
    const curve = new T.CatmullRomCurve3(pts);
    add(g, new T.TubeGeometry(curve, 96, 0.0095, 5, false), c === 1 ? 0x2e2a28 : 0x3f3a36, 'rust');
  }
  // Low taut trip-wire diagonal guy strands
  beam(g, 0x36322f, [-1.42, 0.18, 0.25], [1.42, 0.24, -0.22], 0.007, 'rust', 0.007, 4);
  beam(g, 0x36322f, [-1.40, 0.72, -0.16], [1.38, 0.68, 0.20], 0.007, 'rust', 0.007, 4);
}

// 8. Detailed Fletcher-class WWII Destroyer (boot-top stripe, bridge windows, lattice mast, radar, lifeboats, torpedoes, railings)
function buildWarship(g) {
  const stations = [
    [-8.2, 0.03, 1.12, -0.22],
    [-6.6, 0.44, 1.18, -0.14],
    [-4.3, 0.86, 1.02, -0.06],
    [-1.4, 1.02, 0.90, -0.02],
    [2.4, 0.98, 0.86, -0.02],
    [5.4, 0.78, 0.82, -0.04],
    [7.4, 0.36, 0.78, -0.08],
    [7.9, 0.14, 0.76, -0.10]
  ];
  const makeHullSlice = (yLo, yHi, col, tex) => {
    const pos = [], uv = [], idx = [];
    const ring = 6;
    stations.forEach(([x, hw, deckY, keelY], i) => {
      const kY = Math.max(keelY, yLo);
      const dY = Math.min(deckY, yHi);
      const wFactor = (yHi < 0.4) ? 0.94 : 1.0;
      const profile = [
        [x, kY, 0],
        [x, kY + (dY - kY) * 0.25, hw * 0.72 * wFactor],
        [x, dY, hw * wFactor],
        [x, dY, 0],
        [x, dY, -hw * wFactor],
        [x, kY + (dY - kY) * 0.25, -hw * 0.72 * wFactor],
        [x, kY, 0]
      ];
      profile.forEach(([px, py, pz], j) => {
        pos.push(px, py, pz);
        uv.push(i / (stations.length - 1), j / ring);
        const k = pos.length / 3 - 1;
        if (i > 0 && j > 0) idx.push(k - ring - 2, k - 1, k, k - ring - 2, k, k - ring - 1);
      });
    });
    const hull = new T.BufferGeometry();
    hull.setAttribute('position', new T.Float32BufferAttribute(pos, 3));
    hull.setAttribute('uv', new T.Float32BufferAttribute(uv, 2));
    hull.setIndex(idx);
    hull.computeVertexNormals();
    add(g, hull, col, tex);
  };
  // Dark waterline boot-topping + steel haze-grey upper hull + dark main deck
  makeHullSlice(-0.22, 0.24, 0x262e34, 'rust');
  makeHullSlice(0.20, 1.25, 0x5c6976, 'rust');
  rbox(g, 0x3b444c, -0.2, 0.89, 0, 12.2, 0.06, 1.65, 0.02, 'plain', 1, 1);

  // Midship dazzle camouflage hull band + dark anchor hawsepipe at bow
  rbox(g, 0x3a4652, -0.6, 0.56, 0.0, 4.4, 0.42, 1.98, 0.02, 'plain', 1, 1);
  cyl(g, 0x20252a, -6.9, 0.78, 0.34, 0.07, 0.07, 0.16, 8, 'plain').rotation.x = PI / 2;
  cyl(g, 0x20252a, -6.9, 0.78, -0.34, 0.07, 0.07, 0.16, 8, 'plain').rotation.x = PI / 2;

  // Multi-tiered chamfered bridge superstructure + overhanging bridge wings + dark glass window band!
  rbox(g, 0x62707d, -0.3, 1.18, 0, 6.2, 0.52, 1.34, 0.05, 'plain', 2, 1);
  rbox(g, 0x6d7b88, -1.7, 1.66, 0, 2.55, 0.64, 1.12, 0.05, 'plain', 2, 1);
  rbox(g, 0x73818e, -1.9, 2.18, 0, 1.55, 0.44, 0.94, 0.04, 'plain', 1, 1);
  // Overhanging bridge wings
  rbox(g, 0x667481, -2.0, 2.10, 0, 0.62, 0.24, 1.62, 0.03, 'plain', 1, 1);
  // Dark recessed wheelhouse window slit strip (huge realism boost!)
  rbox(g, 0x161d24, -2.18, 2.28, 0, 1.02, 0.14, 0.98, 0.01, 'plain', 1, 1);
  rbox(g, 0x161d24, -2.68, 2.28, 0, 0.08, 0.14, 0.86, 0.01, 'plain', 1, 1);
  // Open-top Mk 37 gun fire director dome & rangefinder bars
  cyl(g, 0x566470, -1.65, 2.58, 0, 0.34, 0.38, 0.34, 10, 'plain');
  rbox(g, 0x45505a, -1.65, 2.66, 0, 0.16, 0.14, 0.96, 0.02, 'plain', 1, 1);

  // Raked twin tapered oval funnels + steam pipes + blast caps
  const addFunnel = (fx, fh, fr) => {
    const fn = cyl(g, 0x54606c, fx, 1.40 + fh * 0.5, 0, fr * 0.88, fr, fh, 14, 'plain');
    fn.scale.set(1.32, 1, 0.82); fn.rotation.z = -0.18;
    const cap = cyl(g, 0x1e2226, fx + fh * 0.09, 1.40 + fh + 0.08, 0, fr * 0.92, fr * 0.88, 0.18, 14, 'plain');
    cap.scale.set(1.32, 1, 0.82); cap.rotation.z = -0.18;
    // Vertical funnel steam whistle pipe
    beam(g, 0x2b3238, [fx - fr * 0.85, 1.42, 0], [fx - fr * 0.65, 1.40 + fh * 0.92, 0], 0.04, 'plain', 0.035, 6);
  };
  addFunnel(0.35, 1.38, 0.38);
  addFunnel(2.05, 1.18, 0.34);

  // Deckhouses, lifeboats on davits & quintuple torpedo tube rack
  rbox(g, 0x5a6875, 1.25, 1.15, 0, 1.25, 0.44, 0.98, 0.03, 'plain', 1, 1);
  // Torpedo tubes between funnels
  for (const ty of [-0.16, 0, 0.16]) {
    cyl(g, 0x3b444c, 1.22, 1.48, ty, 0.055, 0.055, 1.15, 8, 'plain').rotation.x = PI / 2;
  }
  // Lifeboats slung on port/starboard davits
  for (const side of [-0.82, 0.82]) {
    const boat = rbox(g, 0xd8dad4, 0.15, 1.28, side, 1.18, 0.24, 0.32, 0.09, 'plain', 1, 1);
    beam(g, 0x2b3238, [-0.30, 0.94, side * 0.85], [-0.30, 1.42, side], 0.025, 'plain', 0.02, 5);
    beam(g, 0x2b3238, [0.60, 0.94, side * 0.85], [0.60, 1.42, side], 0.025, 'plain', 0.02, 5);
  }

  // Two super-firing bow turrets + two aft turrets (chamfered sloped armored gunhouses + dual barrels!)
  const addTurret = (tx, ty, dir, scale = 1) => {
    const base = cyl(g, 0x45505a, tx, ty - 0.12, 0, 0.36 * scale, 0.40 * scale, 0.26, 10, 'plain');
    const shield = rbox(g, 0x62707c, tx, ty + 0.14 * scale, 0, 0.96 * scale, 0.44 * scale, 0.78 * scale, 0.09 * scale, 'plain', 1, 1);
    shield.rotation.z = dir * 0.06;
    // Rangefinder ears
    rbox(g, 0x3f4952, tx - dir * 0.20, ty + 0.20 * scale, 0, 0.22, 0.14, 0.94 * scale, 0.02, 'plain', 1, 1);
    // Twin sloped 5-inch cannon barrels
    for (const s of [-0.14 * scale, 0.14 * scale]) {
      const br = cyl(g, 0x282f36, tx + dir * 0.86 * scale, ty + 0.20 * scale, s, 0.028 * scale, 0.042 * scale, 1.18 * scale, 8, 'plain');
      br.rotation.z = dir * -1.44;
    }
  };
  addTurret(-4.75, 1.04, -1, 1.0);  // A turret
  addTurret(-3.45, 1.42, -1, 0.92); // B super-firing turret
  addTurret(3.65, 1.24, 1, 0.90);   // X turret
  addTurret(5.15, 0.92, 1, 0.95);   // Y turret

  // Realistic tripod lattice mast + radar antenna + rigging stay cables!
  beam(g, 0x2c343c, [-0.88, 2.15, 0], [-0.55, 4.45, 0], 0.072, 'plain', 0.036, 8);
  beam(g, 0x2c343c, [-0.30, 1.46, 0.42], [-0.62, 3.65, 0], 0.038, 'plain', 0.024, 6);
  beam(g, 0x2c343c, [-0.30, 1.46, -0.42], [-0.62, 3.65, 0], 0.038, 'plain', 0.024, 6);
  // Cross-yardarms & air-search radar dish
  beam(g, 0x2c343c, [-0.60, 3.60, -0.78], [-0.60, 3.60, 0.78], 0.032, 'plain', 0.032, 6);
  beam(g, 0x2c343c, [-0.56, 4.18, -0.52], [-0.56, 4.18, 0.52], 0.022, 'plain', 0.022, 5);
  rbox(g, 0x3b454e, -0.55, 4.35, 0, 0.10, 0.24, 0.88, 0.015, 'plain', 1, 1);
  // Slanted aerial rigging wires from masthead to bow & stern
  beam(g, 0x1e242a, [-0.55, 4.40, 0], [-6.8, 1.32, 0], 0.012, 'plain', 0.010, 4);
  beam(g, 0x1e242a, [-0.55, 4.40, 0], [5.8, 1.15, 0], 0.012, 'plain', 0.010, 4);

  // Subtle thin bow-to-stern lifeline railing bars on both deck edges
  for (const side of [-0.74, 0.74]) {
    beam(g, 0x323b44, [-5.6, 1.10, side * 0.65], [5.6, 1.04, side * 0.65], 0.014, 'plain', 0.014, 4);
  }
}

// 9. Sharp angular fractured Normandy rocks (ZERO smooth eggs!)
function buildRock(g, rockSeed) {
  const prevSeed = seed;
  seed = rockSeed;
  const geo = new T.IcosahedronGeometry(1.0, 2);
  const p = geo.attributes.position;
  // Displace vertices along sharp ridged noise planes so facets look cleaved & rocky
  const axes = [];
  for (let k = 0; k < 6; k++) {
    const v = V(jit(1), jit(0.8), jit(1)).normalize();
    axes.push({ v, freq: 1.8 + rand() * 2.2, phase: rand() * 6.28, amp: 0.14 + rand() * 0.14 });
  }
  for (let i = 0; i < p.count; i++) {
    let x = p.getX(i), y = p.getY(i), z = p.getZ(i);
    let len = sqrt(x * x + y * y + z * z);
    const nx = x / len, ny = y / len, nz = z / len;
    let disp = 0;
    for (const a of axes) {
      const dot = nx * a.v.x + ny * a.v.y + nz * a.v.z;
      // Sharp ridge abs fold creates crisp rock bevels!
      disp += (1.0 - abs(sin(dot * a.freq + a.phase))) * a.amp - a.amp * 0.45;
    }
    // Flatten underside so rock embeds heavily into beach mud
    let sy = ny < -0.15 ? ny * 0.42 : ny * 0.68;
    const r = max(0.55, 1.0 + disp);
    p.setXYZ(i, nx * r * 1.15, sy * r, nz * r * 0.92);
  }
  // Convert to non-indexed flat-shaded geometry for razor-sharp cleaved rock edges!
  const sharp = geo.toNonIndexed();
  sharp.computeVertexNormals();
  const sp = sharp.attributes.position;
  const uv = new Float32Array(sp.count * 2);
  for (let i = 0; i < sp.count; i++) {
    uv[i * 2] = (sp.getX(i) + sp.getZ(i)) * 0.85;
    uv[i * 2 + 1] = sp.getY(i) * 0.95 + sp.getZ(i) * 0.35;
  }
  sharp.setAttribute('uv', new T.Float32BufferAttribute(uv, 2));
  add(g, sharp, rockSeed % 2 === 0 ? 0xb4b8be : 0x9ea5ad, 'concrete');
  seed = prevSeed;
}

// 10. Beached WWII LCVP Higgins landing craft for expanded D-Day beach depth & Free Cam
function buildHigginsBoat(g) {
  // Hull floor + armored sloping sides
  rbox(g, 0x4b534d, 0, 0.22, 0, 3.2, 0.28, 8.6, 0.04, 'wood', 2, 0.55);
  rbox(g, 0x58625b, -1.48, 0.96, 0.2, 0.28, 1.48, 8.4, 0.03, 'wood', 2, 0.55);
  rbox(g, 0x58625b, 1.48, 0.96, 0.2, 0.28, 1.48, 8.4, 0.03, 'wood', 2, 0.55);
  // Structural vertical steel hull ribs
  for (let rz = -3.4; rz <= 3.6; rz += 1.4) {
    rbox(g, 0x3b413d, -1.32, 0.96, rz, 0.12, 1.32, 0.14, 0.01, 'rust', 1, 1.0);
    rbox(g, 0x3b413d, 1.32, 0.96, rz, 0.12, 1.32, 0.14, 0.01, 'rust', 1, 1.0);
  }
  // Armored transom stern + raised coxswain wheelhouse box
  rbox(g, 0x4f5852, 0, 1.05, 4.18, 3.22, 1.66, 0.36, 0.04, 'rust', 1, 0.6);
  rbox(g, 0x49514b, 0.58, 1.85, 3.15, 1.32, 1.05, 1.36, 0.04, 'rust', 1, 0.8);
  rbox(g, 0x1a2024, 0.58, 2.08, 2.46, 0.84, 0.20, 0.06, 0.01, 'plain', 1, 1.0); // viewing slit
  // Sloped engine bay cover
  rbox(g, 0x444c47, -0.58, 1.15, 2.85, 1.25, 0.72, 2.25, 0.05, 'rust', 1, 0.7);
  // Lowered steel bow loading ramp hitting the wet sand!
  const ramp = rbox(g, 0x45494a, 0, 0.36, -5.15, 2.86, 0.14, 2.35, 0.02, 'rust', 1, 0.6);
  ramp.rotation.x = 0.24;
  // Twin ramp cable stays
  beam(g, 0x26292a, [-1.42, 1.54, -3.95], [-1.36, 0.16, -6.10], 0.018, 'rust', 0.014, 5);
  beam(g, 0x26292a, [1.42, 1.54, -3.95], [1.36, 0.16, -6.10], 0.018, 'rust', 0.014, 5);
}

// 11. Vast sculpted 150m x 82m Normandy beach terrain with dunes, flanking headlands & organic shell crater puddles!
// Remember: Three.js +Z maps to Unity -Z!
// So Unity Z = 18 (shoreline) is Three.js Z = -18! Unity Z = 0 (player cover) is Three.js Z = 0!
function beachHeightAt(ux, uz) {
  // Base gentle beach slope down toward the ocean (uz > 17)
  let h = 0.0;
  if (uz > 14.0) h -= Math.pow((uz - 14.0) * 0.14, 1.45) * 0.32;
  // Slight raised bunker berm around Unity (5.3, 15)
  const bdx = ux - 5.3, bdz = uz - 15.0;
  h += 0.24 * Math.exp(-(bdx * bdx / 42.0 + bdz * bdz / 34.0));
  // Subtle natural undulating sand ripples away from flat cover area
  const playMask = Math.min(1.0, Math.max(0.0, (Math.sqrt(ux * ux + (uz - 5.0) * (uz - 5.0)) - 6.0) / 8.0));
  h += (sin(ux * 0.14) * cos(uz * 0.16) * 0.22 + sin(ux * 0.33 + uz * 0.21) * 0.08) * playMask;
  // Flanking coastal dunes / cliffs further down the expanded beach (|ux| > 22)
  const flank = Math.max(0.0, (abs(ux) - 20.0) / 28.0);
  h += flank * flank * (2.6 + sin(uz * 0.11 + ux * 0.07) * 1.1) * (uz < 19.0 ? 1.0 : 0.25);
  // Subtle rear dune seawall behind player (uz < -10)
  if (uz < -9.0) {
    const rb = (-9.0 - uz) / 10.0;
    h += rb * rb * 2.2;
  }
  // 5 organic shell craters dipping gently below y = -0.02 so the calm tidal puddle plane peeks through with ZERO hard disc edges!
  const craters = [
    [-0.55, 5.2, 2.25, 0.18],
    [1.95, 2.7, 1.55, 0.15],
    [-1.75, 10.6, 2.35, 0.17],
    [0.75, 1.5, 1.05, 0.12],
    [-9.5, 9.2, 2.8, 0.24],
    [12.4, 8.8, 2.6, 0.22],
    [-18.0, 4.5, 3.2, 0.25],
    [21.0, 11.2, 2.9, 0.24]
  ];
  for (const [cx, cz, cr, cd] of craters) {
    const d2 = (ux - cx) * (ux - cx) + (uz - cz) * (uz - cz);
    if (d2 < cr * cr * 2.5) {
      const r = sqrt(d2) / cr;
      // Smooth crater bowl with tiny raised mud rim!
      const bowl = -cd * Math.exp(-r * r * 2.2);
      const rim = cd * 0.22 * Math.exp(-(r - 1.08) * (r - 1.08) * 6.5);
      h += bowl + rim;
    }
  }
  // Keep exact flat grounding directly under player wall (ux in [-3.4, 1.6], uz in [-2.2, 0.8])
  if (ux > -3.8 && ux < 2.0 && uz > -2.8 && uz < 1.2) {
    const ex = Math.min(1.0, Math.min(ux + 3.8, 2.0 - ux) / 0.8);
    const ez = Math.min(1.0, Math.min(uz + 2.8, 1.2 - uz) / 0.8);
    h *= (1.0 - Math.max(0.0, ex * ez));
  }
  return h;
}

function buildBeachTerrain(g) {
  const segX = 110, segZ = 68;
  const minX = -75, maxX = 75;
  const minUZ = -20, maxUZ = 62;
  const pos = [], uv = [], idx = [];
  for (let iz = 0; iz <= segZ; iz++) {
    const tz = iz / segZ;
    const uz = minUZ + tz * (maxUZ - minUZ);
    const tz3 = -uz; // Three.js Z flipped to Unity Z on load
    for (let ix = 0; ix <= segX; ix++) {
      const tx = ix / segX;
      const ux = minX + tx * (maxX - minX);
      const y = beachHeightAt(ux, uz);
      pos.push(ux, y, tz3);
      uv.push(ux * 0.16, uz * 0.16);
    }
  }
  for (let iz = 0; iz < segZ; iz++) {
    for (let ix = 0; ix < segX; ix++) {
      const a = iz * (segX + 1) + ix;
      const b = a + 1;
      const c = a + (segX + 1);
      const d = c + 1;
      // Note: tz3 decreases as iz increases, so winding matches upward normals after Z-flip!
      idx.push(a, c, b, b, c, d);
    }
  }
  const geo = new T.BufferGeometry();
  geo.setAttribute('position', new T.Float32BufferAttribute(pos, 3));
  geo.setAttribute('uv', new T.Float32BufferAttribute(uv, 2));
  geo.setIndex(idx);
  geo.computeVertexNormals();
  // Ensure normals point UP in Three.js (+Y)
  const nAttr = geo.attributes.normal;
  if (nAttr.getY(0) < 0) {
    const arr = geo.index.array;
    for (let i = 0; i < arr.length; i += 3) {
      const tmp = arr[i + 1]; arr[i + 1] = arr[i + 2]; arr[i + 2] = tmp;
    }
    geo.computeVertexNormals();
  }
  add(g, geo, 0xe8e0d4, 'sandmud');
}

function writeAsset(name, buildFn) {
  const model = new T.Group();
  buildFn(model);
  model.updateMatrixWorld(true);
  const parts = new Map();
  model.traverse(obj => {
    if (!obj.geometry) return;
    const key = obj.texture + '_' + obj.color;
    if (!parts.has(key)) parts.set(key, { texture: obj.texture, color: obj.color, vertices: [], indices: [] });
    const part = parts.get(key);
    const offset = part.vertices.length / 8;
    const mesh = obj.geometry.clone().applyMatrix4(obj.matrixWorld);
    const { position, normal, uv } = mesh.attributes;
    for (let i = 0; i < position.count; i++) {
      part.vertices.push(
        position.getX(i), position.getY(i), position.getZ(i),
        normal.getX(i), normal.getY(i), normal.getZ(i),
        uv.getX(i), uv.getY(i)
      );
    }
    const idxCount = mesh.index ? mesh.index.count : position.count;
    for (let i = 0; i < idxCount; i++) part.indices.push(offset + (mesh.index ? mesh.index.getX(i) : i));
  });

  const chunks = [];
  const ints = (...n) => chunks.push(Buffer.from(new Uint32Array(n).buffer));
  ints(parts.size);
  let totalTris = 0;
  for (const { texture, color, vertices, indices } of parts.values()) {
    ints(MAPS.indexOf(texture), color, vertices.length / 8, indices.length);
    chunks.push(Buffer.from(new Float32Array(vertices).buffer), Buffer.from(new Uint32Array(indices).buffer));
    totalTris += indices.length / 3;
  }
  const out = Buffer.concat(chunks);
  fs.writeFileSync(path.join(root, name + '.bytes'), out);
  console.log(`Built ${name}.bytes  (${(out.length / 1024).toFixed(1)} KB, ${totalTris} tris, ${parts.size} sections)`);
}

writeAsset('BrickWall', buildPlayerBrickWall);
writeAsset('EnemyBrick', buildEnemyBrickWall);
writeAsset('Bunker', buildBunker);
writeAsset('SandbagNest', buildSandbagNest);
writeAsset('MgPit', buildMgPit);
writeAsset('Hedgehog', buildHedgehog);
writeAsset('BarbedWire', buildBarbedWire);
writeAsset('Warship', buildWarship);
writeAsset('RockA', g => buildRock(g, 4099));
writeAsset('RockB', g => buildRock(g, 7919));
writeAsset('HigginsBoat', buildHigginsBoat);
writeAsset('BeachTerrain', buildBeachTerrain);
