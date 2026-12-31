// Física e pista: porte direto de Assets/RallyCar/Scripts/Core (C#) para JavaScript.
// Coordenadas iguais às da Unity: x para a direita, y para cima, z para a frente.
'use strict';

const clamp = (v, a, b) => (v < a ? a : v > b ? b : v);
const clamp01 = v => clamp(v, 0, 1);
const lerp = (a, b, t) => a + (b - a) * clamp01(t);
const repeat = (v, l) => v - Math.floor(v / l) * l;
const DEG = 180 / Math.PI;

const V = {
  add: (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]],
  sub: (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]],
  mul: (a, f) => [a[0] * f, a[1] * f, a[2] * f],
  mad: (a, b, f) => [a[0] + b[0] * f, a[1] + b[1] * f, a[2] + b[2] * f],
  dot: (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2],
  cross: (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]],
  len: a => Math.hypot(a[0], a[1], a[2]),
  norm: a => { const l = Math.hypot(a[0], a[1], a[2]) || 1; return [a[0] / l, a[1] / l, a[2] / l]; }
};

// ---------------------------------------------------------------- ruído
const ease = t => t * t * t * (t * (t * 6 - 15) + 10);
const smoothstep = (from, to, v) => ease(clamp01((v - from) / (to - from)));

function hash(x, y) {
  let h = (Math.imul(x, 374761393) + Math.imul(y, 668265263)) >>> 0;
  h = Math.imul(h ^ (h >>> 13), 1274126177) >>> 0;
  return ((h ^ (h >>> 16)) & 0xffffff) / 0xffffff;
}

function noise(x, y) {
  const ix = Math.floor(x), iy = Math.floor(y), tx = ease(x - ix), ty = ease(y - iy);
  const a = hash(ix, iy) + (hash(ix + 1, iy) - hash(ix, iy)) * tx;
  const b = hash(ix, iy + 1) + (hash(ix + 1, iy + 1) - hash(ix, iy + 1)) * tx;
  return (a + (b - a) * ty) * 2 - 1;
}

// ---------------------------------------------------------------- pista
const START_OFFSET = 24;
const ROAD_PROFILE = [
  [-11.2, -0.6], [-8.4, 0.5], [-6.9, 0.85], [-6.1, 0.62], [-5, 0.02], [-2.2, 0], [-1.5, -0.02], [-0.8, 0], [0, 0.015],
  [0.8, 0], [1.5, -0.02], [2.2, 0], [5, 0.02], [6.1, 0.62], [6.9, 0.85], [8.4, 0.5], [11.2, -0.6]
];
const CONTROLS = [
  [0, 0], [0, 130], [18, 250], [90, 340], [205, 345], [275, 265], [235, 165], [290, 80], [395, 95], [455, 205], [425, 330], [490, 440],
  [620, 435], [690, 325], [640, 205], [670, 80], [625, -45], [510, -75], [400, -20], [290, -45], [230, -150], [110, -200], [15, -125]
];

const baseHeight = (x, z) => 13 * noise(x / 210 + 3.7, z / 210 + 1.3) + 4 * noise(x / 75, z / 75);

class Track {
  constructor() {
    const dense = [], n = CONTROLS.length;
    for (let i = 0; i < n; i++) {
      const [a, b, c, d] = [-1, 0, 1, 2].map(k => CONTROLS[(i + k + n) % n]);
      for (let k = 0; k < 64; k++) {
        const t = k / 64;
        dense.push([0, 1].map(q => 0.5 * (2 * b[q] + (c[q] - a[q]) * t + (2 * a[q] - 5 * b[q] + 4 * c[q] - d[q]) * t * t
          + (3 * b[q] - a[q] - 3 * c[q] + d[q]) * t * t * t)));
      }
    }
    const next = i => dense[(i + 1) % dense.length];
    const gap = i => Math.hypot(next(i)[0] - dense[i][0], next(i)[1] - dense[i][1]);
    this.length = dense.reduce((sum, _, i) => sum + gap(i), 0);
    const count = Math.round(this.length / 4);
    this.step = this.length / count;
    this.samples = [];
    let seg = 0, start = 0;
    for (let i = 0; i < count; i++) {
      const d = i * this.step;
      while (start + gap(seg) < d && seg < dense.length - 1) start += gap(seg++);
      const t = (d - start) / gap(seg), p = dense[seg], q = next(seg);
      const x = p[0] + (q[0] - p[0]) * t, z = p[1] + (q[1] - p[1]) * t;
      this.samples.push({ x, y: baseHeight(x, z), z });
    }
    const S = this.samples, at = i => S[(i + count) % count];
    for (let pass = 0; pass < 3; pass++) {
      const h = S.map((_, i) => { let sum = 0; for (let k = -10; k <= 10; k++) sum += at(i + k).y; return sum / 21; });
      h.forEach((y, i) => { S[i].y = y; });
    }
    S.forEach((s, i) => {
      const f = V.norm([at(i + 1).x - at(i - 1).x, 0, at(i + 1).z - at(i - 1).z]);
      s.forward = f;
      s.right = [f[2], 0, -f[0]];
    });
    S.forEach((s, i) => {
      const a = at(i - 2).forward, b = at(i + 2).forward;
      s.curvature = Math.asin(clamp(b[0] * a[2] - b[2] * a[0], -1, 1)) / (4 * this.step);
    });
    this.checkpoints = [1, 2, 3, 4, 5, 6].map(i => this.length * i / 6);
  }

  // Posição e direção a uma distância do pórtico de largada.
  at(distance) {
    const d = repeat(distance + START_OFFSET, this.length) / this.step;
    const i = Math.floor(d) % this.samples.length, a = this.samples[i], b = this.samples[(i + 1) % this.samples.length], t = d - Math.floor(d);
    const forward = V.norm(V.add(V.mul(a.forward, 1 - t), V.mul(b.forward, t)));
    return { position: [a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t], forward, right: [forward[2], 0, -forward[0]] };
  }

  project(x, z) {
    const S = this.samples, n = S.length;
    let best = 0, bestSq = Infinity;
    const test = i => { const dx = x - S[i].x, dz = z - S[i].z, sq = dx * dx + dz * dz; if (sq < bestSq) { bestSq = sq; best = i; } };
    for (let i = 0; i < n; i += 4) test(i);
    const coarse = best;
    for (let k = -3; k < 4; k++) test((coarse + k + n) % n);
    const s = S[best], dx = x - s.x, dz = z - s.z;
    const along = clamp(dx * s.forward[0] + dz * s.forward[2], -this.step, this.step);
    const side = dx * s.right[0] + dz * s.right[2];
    const other = S[(best + (along >= 0 ? 1 : n - 1)) % n];
    return {
      lateral: Math.sqrt(Math.max(0, bestSq - along * along)) * (side < 0 ? -1 : 1),
      distance: repeat(best * this.step + along - START_OFFSET, this.length),
      roadY: s.y + (other.y - s.y) * Math.abs(along) / this.step
    };
  }

  terrainHeight(x, z) {
    const p = this.project(x, z), d = Math.abs(p.lateral);
    const natural = baseHeight(x, z) + smoothstep(50, 170, d) * (16 + 14 * noise(x / 90 + 9, z / 90));
    const shoulder = p.roadY + 0.45 + 0.35 * noise(x / 9, z / 9);
    const h = shoulder + (natural - shoulder) * smoothstep(13, 60, d);
    return { y: h - 1.3 * (1 - smoothstep(7, 12.5, d)), d };
  }
}

function roadProfile(lateral) {
  for (let i = 1; i < ROAD_PROFILE.length; i++) {
    const [x0, y0] = ROAD_PROFILE[i - 1], [x1, y1] = ROAD_PROFILE[i];
    if (lateral >= x0 && lateral <= x1) return y0 + (y1 - y0) * (lateral - x0) / (x1 - x0);
  }
  return -Infinity;
}

// ---------------------------------------------------------------- motor e câmbio
const RAD_TO_RPM = 60 / (2 * Math.PI);
const IDLE = 1000, REDLINE = 7200, FINAL_DRIVE = 4.7;
const RATIOS = [0, 3.2, 2.25, 1.7, 1.33, 1.08, 0.9];
const TORQUE = [[0, 120], [1000, 210], [2000, 310], [3000, 400], [4000, 430], [5000, 420], [6000, 380], [7000, 320], [7600, 230]];

function torqueAt(rpm) {
  for (let i = 1; i < TORQUE.length; i++) {
    if (rpm <= TORQUE[i][0]) return lerp(TORQUE[i - 1][1], TORQUE[i][1], (rpm - TORQUE[i - 1][0]) / (TORQUE[i][0] - TORQUE[i - 1][0]));
  }
  return 230;
}
const engineBrake = rpm => 25 + 45 * clamp01(rpm / REDLINE);

class Drivetrain {
  constructor() { this.manual = false; this.shifts = 0; this.reset(); }
  reset() { this.gear = 1; this.rpm = IDLE; this.shiftTimer = 0; this.cooldown = 0; }
  get shifting() { return this.shiftTimer > 0; }
  get ratio() { return (this.gear < 0 ? -3.4 : RATIOS[this.gear]) * FINAL_DRIVE; }
  get connected() { return this.shifting ? 0 : this.ratio; }
  setGear(g) {
    g = clamp(g, -1, 6);
    if (g === this.gear) return;
    this.gear = g; this.shiftTimer = 0.16; this.cooldown = 0.55; this.shifts++;
  }
  step(dt, throttle, omega, speed, radius) {
    this.shiftTimer = Math.max(0, this.shiftTimer - dt);
    this.cooldown = Math.max(0, this.cooldown - dt);
    if (!this.manual && this.gear >= 1 && this.cooldown <= 0) {
      const road = Math.abs(speed) / radius * RAD_TO_RPM * FINAL_DRIVE;
      if (this.gear < 6 && road * RATIOS[this.gear] > 6500) this.setGear(this.gear + 1);
      else if (this.gear > 1 && road * RATIOS[this.gear] < 3300 && road * RATIOS[this.gear - 1] < 5800) this.setGear(this.gear - 1);
    }
    const ratio = this.connected, open = Math.abs(ratio) < 0.01;
    let target;
    if (open) target = this.shifting ? Math.abs(omega * this.ratio) * RAD_TO_RPM : IDLE + throttle * (REDLINE - IDLE);
    else target = Math.max(omega * ratio * RAD_TO_RPM, IDLE + throttle * 2400);
    this.rpm += (clamp(target, IDLE, REDLINE + 250) - this.rpm) * (1 - Math.exp(-dt * 18));
    if (open) return 0;
    const driven = omega * ratio * RAD_TO_RPM;
    if (driven > REDLINE) return -engineBrake(driven) * ratio;
    let torque = torqueAt(this.rpm) * throttle;
    if (driven > IDLE) torque -= engineBrake(driven) * (1 - throttle);
    return torque * ratio;
  }
}

// ---------------------------------------------------------------- pneus, tração 4x4 e freios
const RADIUS = 0.33, PEAK_SLIP = 0.16, GRIP = 0.82;
const gripCurve = s => Math.sin(1.35 * Math.atan(2.3 * s));

class VehicleModel {
  constructor() {
    this.wheels = [0, 1, 2, 3].map(() => ({ grounded: false, load: 0, vLong: 0, vLat: 0, grip: 1, omega: 0, fLong: 0, fLat: 0, slide: 0 }));
    this.box = new Drivetrain();
    this.steer = 0; this.drift = 0;
  }
  reset() {
    this.box.reset(); this.steer = this.drift = 0;
    for (const w of this.wheels) w.omega = w.fLong = w.fLat = w.slide = 0;
  }
  updateSteering(dt, input, vLong, vLat) {
    const speed = Math.hypot(vLong, vLat);
    this.drift = speed > 2.5 && vLong > 0 ? Math.atan2(vLat, vLong) * DEG : 0;
    const target = clamp(input * lerp(36, 15, speed / 38) + clamp(this.drift * 0.6, -30, 30), -36, 36);
    this.steer += clamp(target - this.steer, -190 * dt, 190 * dt);
  }
  step(dt, throttle, brake, handbrake, speed) {
    const W = this.wheels, open = handbrake > 0.1; // o freio de mão solta o diferencial central
    const omega = open ? (W[0].omega + W[1].omega) / 2 : (W[0].omega + W[1].omega + W[2].omega + W[3].omega) / 4;
    const drive = this.box.step(dt, throttle, omega, speed, RADIUS);
    const engineInertia = 0.14 * this.box.connected ** 2 * 0.25;
    W.forEach((w, i) => {
      const rear = i >= 2;
      let torque = drive * (rear ? 0.27 : 0.23), inertia = 1.3 + engineInertia;
      if (open) { torque = rear ? 0 : drive * 0.25; if (rear) inertia = 1.3; }
      let mu = w.grounded ? GRIP * w.grip : 0;
      if (rear) mu *= lerp(1, 0.72, handbrake);
      let braking = brake * Math.min(rear ? 1500 : 2400, 1.02 * mu * w.load * RADIUS + 40);
      if (rear) braking += handbrake * 2600;
      this.solve(w, dt, torque, braking, inertia, mu);
    });
    const lock = (a, b, k) => { const s = (b.omega - a.omega) * 0.5 * k; a.omega += s; b.omega -= s; };
    lock(W[0], W[1], 0.12);
    lock(W[2], W[3], 0.25);
    if (!open) {
      const s = (W[2].omega + W[3].omega - W[0].omega - W[1].omega) * 0.25 * 0.12;
      W[0].omega += s; W[1].omega += s; W[2].omega -= s; W[3].omega -= s;
    }
  }
  solve(w, dt, torque, braking, inertia, mu) {
    const ref = Math.max(Math.abs(w.vLong), 3) * PEAK_SLIP;
    const s = Math.max(0.001, Math.hypot((w.omega * RADIUS - w.vLong) / ref, w.vLat / ref));
    const k = mu * w.load * gripCurve(s) / s / ref, a = inertia / dt, den = a + RADIUS * RADIUS * k;
    let omega = (a * w.omega + torque + RADIUS * k * w.vLong) / den;
    const stop = braking / den;
    omega = Math.abs(omega) <= stop ? 0 : omega - Math.sign(omega) * stop;
    w.omega = omega;
    w.fLong = k * (omega * RADIUS - w.vLong);
    w.fLat = -k * w.vLat;
    const max = mu * w.load, f = Math.hypot(w.fLong, w.fLat);
    if (f > max && f > 0.001) { w.fLong *= max / f; w.fLat *= max / f; }
    w.slide = w.grounded ? Math.hypot(omega * RADIUS - w.vLong, w.vLat) : 0;
  }
}

// ---------------------------------------------------------------- carro (corpo rígido com suspensão)
const HUBS = [[-0.8, RADIUS, 1.27], [0.8, RADIUS, 1.27], [-0.8, RADIUS, -1.25], [0.8, RADIUS, -1.25]];
const CORNERS = [];
for (const x of [-0.8, 0.8]) for (const z of [-1.95, 1.95]) CORNERS.push([x, 0.36, z], [x * 0.7, 1.42, z * 0.55]);
const MASS = 1250, COM = [0, 0.42, 0.02], INERTIA = [1800, 1900, 620], DROOP = 0.102, RAY = 0.45;

class Car {
  constructor(world) {
    this.world = world;
    this.model = new VehicleModel();
    this.controls = false;
    this.contact = HUBS.map(() => [0, 0, 0]);
    this.normal = HUBS.map(() => [0, 1, 0]);
    this.deep = [false, false, false, false];
    this.hub = [0, 0, 0, 0];
    this.spin = [0, 0, 0, 0];
    this.onImpact = () => {};
    this.place(0);
  }

  place(distance) {
    const s = this.world.track.at(distance);
    const half = Math.atan2(s.forward[0], s.forward[2]) / 2;
    this.q = [0, Math.sin(half), 0, Math.cos(half)];
    this.updateAxes();
    this.com = V.add(V.add(s.position, [0, 0.06, 0]), this.rotate(COM));
    this.v = [0, 0, 0];
    this.w = [0, 0, 0];
    this.model.reset();
    this.distance = repeat(distance, this.world.track.length);
    this.lateral = 0;
    this.throttle = this.brake = this.handbrake = 0;
    this.speed = 0;
    this.grounded = 4;
  }

  updateAxes() {
    const [x, y, z, w] = this.q;
    this.right = [1 - 2 * (y * y + z * z), 2 * (x * y + w * z), 2 * (x * z - w * y)];
    this.up = [2 * (x * y - w * z), 1 - 2 * (x * x + z * z), 2 * (y * z + w * x)];
    this.forward = [2 * (x * z + w * y), 2 * (y * z - w * x), 1 - 2 * (x * x + y * y)];
  }
  rotate(p) { return V.mad(V.mad(V.mul(this.right, p[0]), this.up, p[1]), this.forward, p[2]); }
  get position() { return V.sub(this.com, this.rotate(COM)); }
  get kmh() { return V.len(this.v) * 3.6; }
  velocityAt(p) { return V.add(this.v, V.cross(this.w, V.sub(p, this.com))); }

  push(force, point) {
    this.force = V.add(this.force, force);
    this.torque = V.add(this.torque, V.cross(V.sub(point, this.com), force));
  }

  readPedals(input) {
    if (!this.controls) { this.throttle = 0; this.brake = 1; this.handbrake = 0; return; }
    let { throttle, brake } = input;
    const box = this.model.box;
    if (!box.manual) {
      // No automático, frear parado engata a ré.
      if (box.gear >= 1 && this.speed < 0.8 && brake > 0.1 && throttle < 0.05) box.setGear(-1);
      else if (box.gear <= 0 && this.speed > -0.8 && throttle > 0.05) box.setGear(1);
      if (box.gear === -1) [throttle, brake] = [brake * 0.6, throttle];
    }
    this.throttle = throttle; this.brake = brake; this.handbrake = input.handbrake;
  }

  step(dt, input) {
    const m = this.model;
    this.speed = V.dot(this.v, this.forward);
    const here = this.world.track.project(this.com[0], this.com[2]);
    this.distance = here.distance;
    this.lateral = here.lateral;
    this.readPedals(input);
    m.updateSteering(dt, this.controls ? input.steer : 0, this.speed, V.dot(this.v, this.right));

    this.force = [0, -9.81 * MASS, 0];
    this.torque = [0, 0, 0];
    const origin = this.position, angle = m.steer / DEG, dirs = [];
    this.grounded = 0;
    m.wheels.forEach((w, i) => {
      const from = V.add(origin, this.rotate([HUBS[i][0], HUBS[i][1] + RAY, HUBS[i][2]]));
      const reach = RAY + DROOP + RADIUS;
      const g = this.world.ground(from[0] - this.up[0] * 0.7, from[2] - this.up[2] * 0.7);
      const length = this.up[1] > 0.25 ? (from[1] - g.y) / this.up[1] : Infinity;
      w.grounded = length < reach;
      if (!w.grounded) { w.load = w.vLong = w.vLat = 0; this.hub[i] += (-DROOP - this.hub[i]) * 0.3; return; }
      this.grounded++;
      const point = V.mad(from, this.up, -length), pv = this.velocityAt(point), press = reach - length;
      let load = press * 30000 - V.dot(pv, this.up) * 3300;
      if (press > 0.21) load += (press - 0.21) * 110000;
      w.load = clamp(load, 0, MASS * 9.81 * 1.6);
      const ahead = i < 2 ? V.mad(V.mul(this.forward, Math.cos(angle)), this.right, Math.sin(angle)) : this.forward;
      const f = V.norm(V.mad(ahead, g.normal, -V.dot(ahead, g.normal))), r = V.cross(g.normal, f);
      w.vLong = V.dot(pv, f);
      w.vLat = V.dot(pv, r);
      w.grip = Math.abs(g.lateral) < 5.9 ? 1 : 0.8;
      this.deep[i] = Math.abs(g.lateral) >= 5.9;
      this.contact[i] = point;
      this.normal[i] = g.normal;
      dirs[i] = [f, r];
      this.push(V.mul(g.normal, w.load), point);
      this.hub[i] += (Math.min(press - DROOP, 0.17) - this.hub[i]) * 0.5;
    });

    m.step(dt, this.throttle, this.brake, this.handbrake, this.speed);
    m.wheels.forEach((w, i) => {
      this.spin[i] = repeat(this.spin[i] + w.omega * dt, Math.PI * 2);
      if (!w.grounded) return;
      let f = V.mad(V.mul(dirs[i][0], w.fLong), dirs[i][1], w.fLat);
      if (this.deep[i]) f = V.mad(f, V.mad(this.v, this.normal[i], -V.dot(this.v, this.normal[i])), -60);
      this.push(f, V.mad(this.contact[i], this.up, 0.26));
    });
    this.force = V.mad(this.force, this.v, -(0.55 * V.len(this.v) + (this.grounded ? 8 : 0)));
    if (this.grounded > 1) this.torque = V.mad(this.torque, this.up, -V.dot(this.w, this.up) * 700);

    this.hullContacts(origin);
    this.integrate(dt);
    this.hitObstacles();
  }

  // A lataria encostando na neve (capotagem, barrancos).
  hullContacts(origin) {
    for (const c of CORNERS) {
      const p = V.add(origin, this.rotate(c)), g = this.world.ground(p[0], p[2]), depth = (g.y - p[1]) * g.normal[1];
      if (depth <= 0) continue;
      const pv = this.velocityAt(p), vn = V.dot(pv, g.normal);
      const n = clamp(depth * 90000 - vn * 5000, 0, 60000);
      const slide = V.mad(pv, g.normal, -vn), l = V.len(slide);
      this.push(V.mad(V.mul(g.normal, n), slide, -0.12 * n / Math.max(l, 0.5)), p);
    }
  }

  integrate(dt) {
    this.v = V.mad(this.v, this.force, dt / MASS);
    const local = [this.right, this.up, this.forward].map((a, i) => V.dot(this.torque, a) / INERTIA[i]);
    this.w = V.mul(V.mad(this.w, this.rotate(local), dt), 1 - 0.35 * dt);
    const wl = V.len(this.w);
    if (wl > 9) this.w = V.mul(this.w, 9 / wl);
    this.com = V.mad(this.com, this.v, dt);
    const [x, y, z, w] = this.q, [a, b, c] = V.mul(this.w, dt / 2);
    const q = [x + a * w + b * z - c * y, y + b * w + c * x - a * z, z + c * w + a * y - b * x, w - a * x - b * y - c * z];
    const n = Math.hypot(...q);
    this.q = q.map(k => k / n);
    this.updateAxes();
  }

  hitObstacles() {
    const p = this.position;
    for (const o of this.world.near(p[0], p[2])) {
      if (p[1] > o.y + o.height) continue;
      for (const along of [-1.3, 0, 1.3]) {
        const cx = p[0] + this.forward[0] * along, cz = p[2] + this.forward[2] * along;
        const dx = cx - o.x, dz = cz - o.z, d = Math.hypot(dx, dz), overlap = o.radius + 0.82 - d;
        if (overlap <= 0 || d < 0.001) continue;
        const n = [dx / d, 0, dz / d], point = [o.x + n[0] * o.radius, this.com[1], o.z + n[2] * o.radius];
        this.com = V.mad(this.com, n, overlap);
        const vn = V.dot(this.velocityAt(point), n);
        if (vn < 0) {
          const arm = V.cross(V.sub(point, this.com), n);
          const j = -1.15 * vn / (1 / MASS + arm[1] * arm[1] / INERTIA[1]);
          this.v = V.mad(this.v, n, j / MASS);
          this.w[1] += arm[1] * j / INERTIA[1];
          if (vn < -1.5) this.onImpact(-vn);
        }
        return;
      }
    }
  }
}
