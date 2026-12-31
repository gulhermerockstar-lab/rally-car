// Geometria do carro e do cenário: porte de CarMesh.cs, WorldMesh.cs e MeshData.cs.
'use strict';

const hex = n => [(n >> 16 & 255) / 255, (n >> 8 & 255) / 255, (n & 255) / 255];
const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * clamp01(t));
const C = {
  snow: hex(0xEEF4FA), shade: hex(0xC3D4E6), ice: hex(0xB4C8DA), rut: hex(0x93AABF), pine: hex(0x2A524A), pineDark: hex(0x1D3C39),
  bark: hex(0x4A3A32), rock: hex(0x5F6C7B), red: hex(0xD9281E), white: hex(0xF5F5F0), yellow: hex(0xFFB81C), ink: hex(0x111C2B),
  rubber: hex(0x17191D), glass: hex(0x1B2A38), metal: hex(0x8C96A1), sky: hex(0x3B75B4), horizon: hex(0xD9E6F0), mountain: hex(0x8FAAC6), skin: hex(0xD08A4E)
};
const X = [1, 0, 0], Y = [0, 1, 0], Z = [0, 0, 1];

class Mesh {
  constructor() { this.position = []; this.normal = []; this.color = []; this.index = []; }
  vertex(p, n, c) { this.position.push(...p); this.normal.push(...n); this.color.push(...c); return this.position.length / 3 - 1; }
  tri(a, b, c, color) {
    const n = V.cross(V.sub(b, a), V.sub(c, a)), l = V.len(n);
    if (l < 1e-6) return;
    const u = V.mul(n, 1 / l);
    this.index.push(this.vertex(a, u, color), this.vertex(b, u, color), this.vertex(c, u, color));
  }
  quad(a, b, c, d, color) { this.tri(a, b, c, color); this.tri(a, c, d, color); }
  hexa(a, b, c, d, e, f, g, h, color) {
    for (const q of [[e, h, g, f], [a, b, c, d], [a, e, f, b], [d, c, g, h], [a, d, h, e], [b, f, g, c]]) this.quad(...q, color);
  }
  box(center, size, color, right = X, up = Y, forward = Z) {
    const p = (x, y, z) => V.mad(V.mad(V.mad(center, right, x * size[0] / 2), up, y * size[1] / 2), forward, z * size[2] / 2);
    this.hexa(p(-1, -1, -1), p(1, -1, -1), p(1, -1, 1), p(-1, -1, 1), p(-1, 1, -1), p(1, 1, -1), p(1, 1, 1), p(-1, 1, 1), color);
  }
  cylinder(from, to, r0, r1, sides, side, cap) {
    const axis = V.norm(V.sub(to, from)), u = V.norm(V.cross(axis, Math.abs(axis[1]) < 0.9 ? Y : X)), v = V.cross(axis, u);
    const dir = i => { const t = i * 2 * Math.PI / sides; return V.add(V.mul(u, Math.cos(t)), V.mul(v, Math.sin(t))); };
    for (let i = 0; i < sides; i++) {
      const d0 = dir(i), d1 = dir(i + 1);
      this.quad(V.mad(from, d0, r0), V.mad(from, d1, r0), V.mad(to, d1, r1), V.mad(to, d0, r1), side);
      if (r1 > 0.001) this.tri(to, V.mad(to, d0, r1), V.mad(to, d1, r1), cap);
      if (r0 > 0.001) this.tri(from, V.mad(from, d1, r0), V.mad(from, d0, r0), cap);
    }
  }
  // Cone aberto em pé, mais barato que um cilindro com tampas.
  skirt(low, high, r0, r1, sides, turn, color) {
    const dir = i => { const a = turn + i * 2 * Math.PI / sides; return [Math.sin(a), 0, Math.cos(a)]; };
    for (let i = 0; i < sides; i++) {
      const d0 = dir(i), d1 = dir(i + 1);
      if (r1 > 0) this.quad(V.mad(low, d0, r0), V.mad(high, d0, r1), V.mad(high, d1, r1), V.mad(low, d1, r0), color);
      else this.tri(V.mad(low, d0, r0), high, V.mad(low, d1, r0), color);
    }
  }
  grid(cols, rows) {
    for (let r = 0; r < rows; r++) for (let c = 0; c < cols - 1; c++) {
      const a = r * cols + c, b = a + cols;
      this.index.push(a, b, b + 1, a, b + 1, a + 1);
    }
  }
}

// ---------------------------------------------------------------- carro
function buildCarBody() {
  const m = new Mesh(), P = (x, y, z) => [x, y, z], dark = C.rubber, both = [-1, 1];
  const ring = ([z, floor, sill, shoulder, top, w]) => [
    [w * 0.86, floor, z], [w, sill, z], [w, shoulder, z], [w * 0.86, top, z], [-w * 0.86, top, z], [-w, shoulder, z], [-w, sill, z], [-w * 0.86, floor, z]];
  const rings = [
    [-2, 0.44, 0.52, 0.78, 0.86, 0.7], [-1.8, 0.3, 0.42, 0.84, 1, 0.83], [-0.9, 0.23, 0.36, 0.82, 0.99, 0.86], [0.8, 0.23, 0.36, 0.78, 0.96, 0.86],
    [1.45, 0.26, 0.38, 0.72, 0.87, 0.84], [1.9, 0.3, 0.4, 0.62, 0.74, 0.77], [2.05, 0.36, 0.42, 0.56, 0.62, 0.64]].map(ring);
  for (let i = 0; i < rings.length - 1; i++) for (let k = 0; k < 8; k++) {
    const n = (k + 1) % 8;
    m.quad(rings[i][k], rings[i][n], rings[i + 1][n], rings[i + 1][k], k === 0 || k > 5 ? dark : C.red);
  }
  const back = rings[0], front = rings[rings.length - 1];
  for (let i = 1; i < 7; i++) { m.tri(front[0], front[i], front[i + 1], C.red); m.tri(back[0], back[i + 1], back[i], C.red); }

  // Cabine e vidros.
  const a = P(-0.73, 0.97, -1.78), b = P(0.73, 0.97, -1.78), c = P(0.74, 0.94, 0.88), d = P(-0.74, 0.94, 0.88);
  const e = P(-0.57, 1.43, -1.38), f = P(0.57, 1.43, -1.38), g = P(0.57, 1.45, 0.16), h = P(-0.57, 1.45, 0.16);
  m.hexa(a, b, c, d, e, f, g, h, C.red);
  m.box(P(0, 1.455, -0.6), P(1, 0.02, 1.35), C.white);
  const pane = (bl, tl, tr, br, v0, v1, u0, u1, color = C.glass) => {
    const n = V.mul(V.norm(V.cross(V.sub(tl, bl), V.sub(tr, bl))), 0.008), mixV = (p, q, t) => V.mad(p, V.sub(q, p), t);
    const at = (u, v) => V.add(mixV(mixV(bl, tl, v), mixV(br, tr, v), u), n);
    m.quad(at(u0, v0), at(u0, v1), at(u1, v1), at(u1, v0), color);
  };
  pane(a, e, f, b, 0.07, 0.93, 0.16, 0.88);
  pane(c, g, h, d, 0.08, 0.8, 0.07, 0.93);
  pane(c, g, h, d, 0.82, 0.98, 0.05, 0.95, C.white);
  pane(d, h, e, a, 0.12, 0.88, 0.1, 0.46);
  pane(d, h, e, a, 0.12, 0.88, 0.51, 0.9);
  pane(b, f, g, c, 0.12, 0.88, 0.54, 0.9);
  pane(b, f, g, c, 0.12, 0.88, 0.1, 0.49);

  for (const s of both) {
    for (const z of [1.27, -1.25]) {
      m.cylinder(P(s * 0.6, 0.35, z), P(s * 0.872, 0.35, z), 0.4, 0.4, 14, dark, dark);
      for (let i = 0; i < 7; i++) {
        const t = Math.PI * (i + 0.5) / 7, dir = P(0, Math.sin(t), Math.cos(t)), tan = P(0, Math.cos(t), -Math.sin(t));
        m.box(V.mad(P(s * 0.86, 0.35, z), dir, 0.415), P(0.13, 0.055, 0.2), C.red, X, dir, tan);
      }
      m.box(P(s * 0.8, 0.26, z - 0.5), P(0.24, 0.3, 0.03), C.red);
    }
    m.box(P(s * 0.86, 0.27, 0), P(0.1, 0.12, 1.45), dark);
    m.box(P(s * 0.9, 1.04, 0.62), P(0.2, 0.12, 0.1), C.white);
    m.box(P(s * 0.865, 0.62, -0.05), P(0.03, 0.34, 0.8), C.white);
    m.box(P(s * 0.884, 0.735, -0.05), P(0.012, 0.05, 0.2), dark); // número 7
    const up = P(0, 0.93, s * 0.37);
    m.box(P(s * 0.884, 0.61, -0.05 + s * 0.035), P(0.012, 0.25, 0.05), dark, X, up, P(0, -up[2], up[1]));
    m.box(P(s * 0.53, 0.55, 1.99), P(0.24, 0.13, 0.16), C.white);
    m.box(P(s * 0.48, 1.44, -1.52), P(0.04, 0.3, 0.26), dark);
    m.box(P(s * 0.72, 1.58, -1.66), P(0.03, 0.24, 0.44), C.white);
  }
  const stripe = (z0, y0, z1, y1) => m.quad(P(0.14, y0 + 0.012, z0), P(-0.14, y0 + 0.012, z0), P(-0.14, y1 + 0.012, z1), P(0.14, y1 + 0.012, z1), C.white);
  stripe(0.82, 0.965, 1.45, 0.875);
  stripe(1.45, 0.875, 1.9, 0.745);
  m.box(P(0, 0.95, 1.12), P(0.34, 0.06, 0.3), dark);
  m.box(P(0, 0.37, 2.03), P(1.22, 0.16, 0.1), dark);
  m.box(P(0, 0.25, 1.7), P(1.1, 0.05, 0.6), C.metal);
  m.box(P(0, 0.66, 2.02), P(1.02, 0.04, 0.05), dark);
  for (let i = 0; i < 4; i++) m.cylinder(P(-0.39 + i * 0.26, 0.79, 1.93), P(-0.39 + i * 0.26, 0.79, 2.07), 0.085, 0.115, 10, dark, C.yellow);
  m.box(P(0, 0.44, -1.98), P(1.34, 0.18, 0.12), dark);
  m.cylinder(P(0.45, 0.36, -1.85), P(0.45, 0.36, -2.12), 0.06, 0.06, 8, C.metal, dark);
  m.hexa(P(-0.16, 1.45, -0.42), P(0.16, 1.45, -0.42), P(0.18, 1.45, 0.02), P(-0.18, 1.45, 0.02),
         P(-0.14, 1.49, -0.42), P(0.14, 1.49, -0.42), P(0.18, 1.57, 0.02), P(-0.18, 1.57, 0.02), dark);
  m.box(P(0, 1.6, -1.66), P(1.42, 0.04, 0.36), C.red, X, P(0, 0.985, 0.17), P(0, -0.17, 0.985));
  m.cylinder(P(0.3, 1.45, -0.7), P(0.36, 1.95, -1), 0.012, 0.004, 4, dark, dark);
  return m;
}

function buildBrakeLights() {
  const m = new Mesh();
  for (const s of [-1, 1]) m.box([s * 0.6, 0.73, -1.955], [0.24, 0.15, 0.1], C.red);
  m.box([0, 1.36, -1.5], [0.4, 0.04, 0.05], C.red);
  return m;
}

function buildWheel() {
  const m = new Mesh(), w = 0.12;
  m.cylinder([-w, 0, 0], [w, 0, 0], RADIUS, RADIUS, 18, C.rubber, C.rubber);
  for (const s of [-1, 1]) {
    m.cylinder([s * w, 0, 0], [s * (w + 0.012), 0, 0], 0.225, 0.21, 14, C.white, C.metal);
    m.cylinder([s * w, 0, 0], [s * (w + 0.035), 0, 0], 0.05, 0.04, 8, C.red, C.red);
    for (let i = 0; i < 6; i++) {
      const a = i * Math.PI / 3, dir = [0, Math.sin(a), Math.cos(a)], tan = [0, Math.cos(a), -Math.sin(a)];
      m.box(V.mad([s * (w + 0.015), 0, 0], dir, 0.125), [0.02, 0.05, 0.17], C.white, X, tan, dir);
    }
  }
  return m;
}

// ---------------------------------------------------------------- cenário
const CELL = 6, CHUNK = 30, MARGIN = 190;
const BANNER = [
  '1111 0110 1000 1000 1001      1111 0110 1111',
  '1001 1001 1000 1000 1001      1000 1001 1001',
  '1111 1111 1000 1000 0110      1000 1111 1111',
  '1010 1001 1000 1000 0110      1000 1001 1010',
  '1001 1001 1111 1111 0110      1111 1001 1001'
];

class World {
  constructor() {
    this.track = new Track();
    const xs = this.track.samples.map(s => s.x), zs = this.track.samples.map(s => s.z);
    const x0 = Math.min(...xs), x1 = Math.max(...xs), z0 = Math.min(...zs), z1 = Math.max(...zs);
    this.minX = x0 - MARGIN;
    this.minZ = z0 - MARGIN;
    this.nx = Math.ceil((x1 - x0 + MARGIN * 2) / CELL / CHUNK) * CHUNK;
    this.nz = Math.ceil((z1 - z0 + MARGIN * 2) / CELL / CHUNK) * CHUNK;
    this.center = [(x0 + x1) / 2, 0, (z0 + z1) / 2];
    this.cells = new Map();
    this.buildTerrain();
    this.buildRoad();
    this.buildForest();
    this.buildProps();
    this.buildMountains();
  }

  addObstacle(p, radius, height) {
    const o = { x: p[0], y: p[1], z: p[2], radius, height };
    const cx = Math.floor(p[0] / 12), cz = Math.floor(p[2] / 12);
    for (let i = -1; i <= 1; i++) for (let j = -1; j <= 1; j++) {
      const key = (cx + i) + ',' + (cz + j);
      if (!this.cells.has(key)) this.cells.set(key, []);
      this.cells.get(key).push(o);
    }
  }
  near(x, z) { return this.cells.get(Math.floor(x / 12) + ',' + Math.floor(z / 12)) || []; }

  // Altura do chão exatamente como desenhada: o maior entre a estrada e a malha do terreno.
  height(x, z, p) {
    const w = this.nx + 3;
    const gx = clamp((x - this.minX) / CELL + 1, 0, this.nx + 1.99), gz = clamp((z - this.minZ) / CELL + 1, 0, this.nz + 1.99);
    const i = Math.floor(gx), j = Math.floor(gz), u = gx - i, v = gz - j, h = this.heights, at = j * w + i;
    const a = h[at], b = h[at + w], c = h[at + w + 1], d = h[at + 1];
    const terrain = v > u ? a + (b - a) * v + (c - b) * u : a + (d - a) * u + (c - d) * v;
    return Math.max(terrain, p.roadY + roadProfile(p.lateral));
  }
  ground(x, z) {
    const p = this.track.project(x, z), e = 0.35;
    const y = this.height(x, z, p);
    const hx = this.height(x + e, z, this.track.project(x + e, z)), hz = this.height(x, z + e, this.track.project(x, z + e));
    return { y, lateral: p.lateral, normal: V.norm([y - hx, e, y - hz]) };
  }

  buildTerrain() {
    const w = this.nx + 3, d = this.nz + 3, h = this.heights = new Float32Array(w * d);
    for (let j = 0; j < d; j++) for (let i = 0; i < w; i++) h[j * w + i] = this.track.terrainHeight(this.minX + (i - 1) * CELL, this.minZ + (j - 1) * CELL).y;
    this.terrain = [];
    for (let cj = 0; cj < this.nz / CHUNK; cj++) for (let ci = 0; ci < this.nx / CHUNK; ci++) {
      const m = new Mesh();
      for (let j = 0; j <= CHUNK; j++) for (let i = 0; i <= CHUNK; i++) {
        const gx = ci * CHUNK + i, gz = cj * CHUNK + j, at = (gz + 1) * w + gx + 1, x = this.minX + gx * CELL, z = this.minZ + gz * CELL;
        const n = V.norm([h[at - 1] - h[at + 1], 2 * CELL, h[at - w] - h[at + w]]);
        m.vertex([x, h[at], z], n, mix(C.snow, C.shade, clamp01((1 - n[1]) * 3.5 + 0.18 + 0.18 * noise(x / 31, z / 31))));
      }
      m.grid(CHUNK + 1, CHUNK);
      this.terrain.push(m);
    }
  }

  buildRoad() {
    const S = this.track.samples, n = S.length, cols = ROAD_PROFILE.length;
    const point = (i, c) => {
      i = (i + n) % n;
      const s = S[i], [x, y] = ROAD_PROFILE[c];
      return [s.x + s.right[0] * x, s.y + y + (Math.abs(x) > 5.5 ? 0.16 * noise(i * 0.45, x) : 0), s.z + s.right[2] * x];
    };
    const tint = (i, c) => {
      const x = Math.abs(ROAD_PROFILE[c][0]);
      if (x > 6) return C.snow;
      let ice = mix(C.ice, C.snow, 0.22 + 0.22 * noise(i * 0.21, c * 0.7));
      if (x > 1.2 && x < 1.8) ice = mix(ice, C.rut, 0.75);
      return x > 4 ? mix(ice, C.snow, 0.6) : ice;
    };
    this.road = [];
    for (let start = 0; start < n; start += 60) {
      const m = new Mesh(), rows = Math.min(60, n - start);
      for (let r = 0; r <= rows; r++) for (let c = 0; c < cols; c++) {
        const i = (start + r) % n;
        const along = V.sub(point(i + 1, c), point(i - 1, c)), across = V.sub(point(i, Math.min(c + 1, cols - 1)), point(i, Math.max(c - 1, 0)));
        m.vertex(point(i, c), V.norm(V.cross(along, across)), tint(i, c));
      }
      m.grid(cols, rows);
      this.road.push(m);
    }
  }

  buildForest() {
    const spacing = 10.5, chunks = new Map(), nx = Math.floor(this.nx * CELL / spacing), nz = Math.floor(this.nz * CELL / spacing);
    for (let j = 1; j < nz - 1; j++) for (let i = 1; i < nx - 1; i++) {
      const x = this.minX + (i + 0.15 + 0.7 * hash(i, j + 5000)) * spacing, z = this.minZ + (j + 0.15 + 0.7 * hash(i + 5000, j)) * spacing;
      const t = this.track.terrainHeight(x, z);
      if (t.d < 13.5 || t.d > 105) continue;
      const roll = hash(i + 900, j + 900);
      if (roll > 0.42 + 0.36 * noise(x / 85, z / 85) - t.d * 0.0012 && roll < 0.985) continue;
      const key = Math.floor((x - this.minX) / 180) + ',' + Math.floor((z - this.minZ) / 180);
      if (!chunks.has(key)) chunks.set(key, new Mesh());
      const m = chunks.get(key), p = [x, t.y - 0.25, z], size = 0.75 + 0.65 * hash(i + 77, j + 33), up = (k, dx = 0) => [p[0] + dx * size, p[1] + k * size, p[2]];
      if (roll >= 0.985) {
        const r = size * 1.5, mid = [p[0] + 0.1 * r, p[1] + 0.75 * r, p[2]];
        m.skirt(p, mid, r, r * 0.75, 6, hash(i, j), C.rock);
        m.skirt(mid, [p[0] + 0.15 * r, p[1] + 1.1 * r, p[2]], r * 0.78, 0, 6, hash(i, j), C.snow);
        if (t.d < 45) this.addObstacle(p, size * 1.3, size * 2);
        continue;
      }
      const turn = hash(i, j) * 3;
      m.skirt(p, up(1.5), 0.22 * size, 0.18 * size, 4, turn, C.bark);
      let y = 1;
      for (let tier = 0; tier < 3; tier++) {
        const r = (1.95 - tier * 0.5) * size, h = 2.5 - tier * 0.25;
        m.skirt(up(y), up(y + h * 0.42), r, r * 0.58, 6, turn + tier, mix(C.pine, C.pineDark, turn / 3));
        m.skirt(up(y + h * 0.42), up(y + h), r * 0.6, 0, 6, turn + tier, C.snow);
        y += h * 0.62;
      }
      if (t.d < 45) this.addObstacle(p, 0.35 * size, 5);
    }
    this.forest = [...chunks.values()];
  }

  buildProps() {
    const m = this.props = new Mesh(), at = (s, side, y) => [s.x + s.right[0] * side, s.y + y, s.z + s.right[2] * side];
    this.track.samples.forEach((s, i) => {
      if (Math.abs(s.curvature) > 1 / 75) {
        if (i % 2) return;
        const side = s.curvature > 0 ? -1 : 1, p = at(s, side * 7.4, 1.35);
        m.box(p, [2, 0.62, 0.08], i / 2 % 2 ? C.white : C.red, s.forward, Y, V.mul(s.right, side));
        for (const k of [-0.7, 0.7]) m.box(V.add(V.mad(p, s.forward, k), [0, -0.7, 0]), [0.09, 1.3, 0.09], C.ink);
      } else if (i % 7 === 0) {
        for (const side of [-6.9, 6.9]) { m.box(at(s, side, 1.1), [0.09, 1.6, 0.09], C.yellow); m.box(at(s, side, 1.95), [0.11, 0.22, 0.11], C.ink); }
      }
    });
    const gate = (s, height, main, second) => {
      for (const side of [-6.8, 6.8]) {
        const foot = V.mad(s.position, s.right, side);
        for (let k = 0; k < 4; k++) m.box(V.add(foot, [0, height * (k + 0.5) / 4, 0]), [0.6, height / 4, 0.6], k % 2 ? second : main, s.right, Y, s.forward);
        this.addObstacle(foot, 0.4, height);
      }
      m.box(V.add(s.position, [0, height + 0.55, 0]), [14.5, 1.3, 0.5], main, s.right, Y, s.forward);
      m.box(V.add(s.position, [0, height + 1.28, 0]), [14.7, 0.16, 0.7], C.snow, s.right, Y, s.forward);
    };
    const start = this.track.at(0);
    gate(start, 5.4, C.red, C.white);
    BANNER.forEach((line, row) => [...line].forEach((ch, col) => {
      if (ch !== '1') return;
      const p = V.mad(V.mad(V.add(start.position, [0, 5.95 + (2 - row) * 0.18, 0]), start.right, (col - (line.length - 1) / 2) * 0.18), start.forward, -0.27);
      m.box(p, [0.18, 0.18, 0.06], C.white, start.right, Y, start.forward);
    }));
    const jackets = [C.red, C.yellow, C.sky, C.pine, C.white];
    this.track.checkpoints.forEach((d, g) => {
      if (g < 5) gate(this.track.at(d), 4.6, C.yellow, C.ink);
      for (let k = 0; k < 14; k++) {
        const side = k % 2 ? -1 : 1, s = this.track.at(d + 6 + k * 1.9 + hash(g, k));
        const p = V.add(V.mad(s.position, s.right, side * (9.3 + 1.3 * hash(k, g + 50))), [0, 0.15, 0]), face = V.mul(s.right, -side), right = V.cross(Y, face);
        for (const [y, size, color] of [[0.4, [0.34, 0.8, 0.22], C.ink], [1.1, [0.5, 0.65, 0.3], jackets[(k + g) % 5]],
          [1.57, [0.22, 0.24, 0.22], C.skin], [1.74, [0.26, 0.14, 0.26], jackets[(k + g) % 5]]]) m.box(V.add(p, [0, y, 0]), size, color, right, Y, face);
      }
    });
  }

  buildMountains() {
    const m = this.mountains = new Mesh();
    for (const layer of [0, 1]) for (let i = 0; i < 34; i++) {
      const a = (i + layer * 0.5 + hash(i, layer) * 0.5) * 2 * Math.PI / 34, r = layer ? 820 : 1050, h = (layer ? 105 : 210) * (0.55 + 0.75 * hash(i + 40, layer));
      const p = V.add(this.center, [Math.sin(a) * r, -45, Math.cos(a) * r]), wide = h * 1.25 + 70, shoulder = V.add(p, [0, h * 0.55, 0]);
      m.skirt(p, shoulder, wide, wide * 0.5, 7, i * 1.7, mix(C.mountain, C.horizon, layer ? 0.15 : 0.45));
      m.skirt(shoulder, V.add(p, [hash(i, 3) * 20, h, 0]), wide * 0.5, 0, 7, i * 1.7, mix(C.snow, C.horizon, layer ? 0.2 : 0.5));
    }
  }
}
