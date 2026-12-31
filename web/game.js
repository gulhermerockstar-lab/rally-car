// Jogo: gráficos (three.js), som sintetizado, controles, telas e regras da corrida.
'use strict';
{
  const $ = id => document.getElementById(id);
  const GOLD = 125, SILVER = 140, BRONZE = 165, START_SECONDS = 40, GATE_SECONDS = 27, GRID = -9, DT = 0.01;
  const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const phone = matchMedia('(pointer: coarse)').matches;

  // ---------------------------------------------------------------- preferências
  const store = {
    get(key, fallback) { try { return JSON.parse(localStorage.getItem('rallycar.' + key)) ?? fallback; } catch { return fallback; } },
    set(key, value) { try { localStorage.setItem('rallycar.' + key, JSON.stringify(value)); } catch { /* sem armazenamento, o jogo segue */ } }
  };
  const options = { manual: store.get('manual', false), touch: store.get('touch', phone), sound: store.get('sound', 80) };
  let best = store.get('best', 0);

  const clockText = s => {
    const h = Math.max(0, Math.floor(s * 100)), two = n => String(n).padStart(2, '0');
    return Math.floor(h / 6000) + ':' + two(Math.floor(h / 100) % 60) + '.' + two(h % 100);
  };

  // ---------------------------------------------------------------- controles
  const input = { steer: 0, throttle: 0, brake: 0, handbrake: 0 };
  const keys = new Set(), touch = { steer: 0, throttle: 0, brake: 0, handbrake: 0 };
  const ramp = { steer: 0, throttle: 0, brake: 0 };
  let limit = 1, padButtons = [];

  const actions = {
    KeyE: () => shift(1), KeyQ: () => shift(-1), KeyT: () => state === 'running' && toggle('gearbox'),
    KeyC: () => nextView(), KeyR: () => respawn(), Escape: () => togglePause(), KeyP: () => togglePause(),
    KeyX: () => changeLimit(0.1), KeyZ: () => changeLimit(-0.1), Equal: () => changeLimit(0.1), Minus: () => changeLimit(-0.1)
  };
  addEventListener('keydown', e => {
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    if (racing() && /^(Arrow|Space)/.test(e.code)) e.preventDefault();
    if (e.repeat) return;
    keys.add(e.code);
    actions[e.code]?.();
  });
  addEventListener('keyup', e => keys.delete(e.code));
  addEventListener('wheel', e => { if (racing()) changeLimit(e.deltaY < 0 ? 0.1 : -0.1); }, { passive: true });
  addEventListener('blur', () => { keys.clear(); if (state === 'running') togglePause(); });
  document.addEventListener('visibilitychange', () => { if (document.hidden && state === 'running') togglePause(); });
  document.addEventListener('contextmenu', e => { if (e.target.closest('.pad, canvas')) e.preventDefault(); });

  function changeLimit(d) { limit = clamp(Math.round((limit + d) * 10) / 10, 0.2, 1); }

  const toward = (v, target, step) => v + clamp(target - v, -step, step);
  const strongest = (...v) => v.reduce((a, b) => (Math.abs(b) > Math.abs(a) ? b : a));

  function readGamepad() {
    let pad = null;
    try { pad = [...navigator.getGamepads()].find(p => p && p.connected); } catch { /* bloqueado pelo navegador */ }
    if (!pad) return { steer: 0, throttle: 0, brake: 0, handbrake: 0 };
    const value = i => pad.buttons[i]?.value || 0, down = pad.buttons.map(b => b.pressed);
    const pressed = i => down[i] && !padButtons[i];
    if (pressed(5)) shift(1);
    if (pressed(4)) shift(-1);
    if (pressed(12)) actions.KeyT();
    if (pressed(3)) nextView();
    if (pressed(8)) respawn();
    if (pressed(9)) togglePause();
    if (pressed(0) && !racing()) document.querySelector('.screen:not([hidden]) .go')?.click();
    padButtons = down;
    const x = Math.abs(pad.axes[0]) < 0.08 ? 0 : pad.axes[0];
    return { steer: Math.sign(x) * Math.abs(x) ** 1.4, throttle: value(7), brake: value(6), handbrake: down[0] ? 1 : 0 };
  }

  function readInput(dt) {
    const on = (...codes) => codes.some(c => keys.has(c)), pad = readGamepad();
    const steer = (on('KeyD', 'ArrowRight') ? 1 : 0) - (on('KeyA', 'ArrowLeft') ? 1 : 0);
    ramp.steer = toward(ramp.steer, steer, dt * (!steer || steer * ramp.steer < 0 ? 6 : 3.2));
    const gas = on('KeyW', 'ArrowUp') ? limit : 0;
    ramp.throttle = toward(ramp.throttle, gas, dt * (gas > ramp.throttle ? 2.8 : 6));
    ramp.brake = toward(ramp.brake, on('KeyS', 'ArrowDown') ? 1 : 0, dt * 5);
    input.steer = strongest(ramp.steer, pad.steer, touch.steer);
    input.throttle = Math.max(ramp.throttle, pad.throttle, touch.throttle);
    input.brake = Math.max(ramp.brake, pad.brake, touch.brake);
    input.handbrake = Math.max(on('Space') ? 1 : 0, pad.handbrake, touch.handbrake);
  }

  // Botões da tela: pedais medem a altura do dedo; o volante, a distância do centro.
  const releases = [];
  function pad(id, kind, changed) {
    const el = $(id), fill = el.querySelector('i');
    let pointer = null;
    const set = v => {
      if (kind === 'pedal') fill.style.transform = `scaleY(${v})`;
      else if (kind === 'steer') fill.style.transform = `translateX(${v * el.clientWidth * 0.34}px)`;
      else el.classList.toggle('on', v > 0);
      changed(v);
    };
    const read = e => {
      const r = el.getBoundingClientRect();
      if (kind === 'pedal') set(clamp01(((r.bottom - e.clientY) / r.height - 0.08) / 0.8));
      else if (kind === 'steer') set(clamp((e.clientX - r.left - r.width / 2) / (r.width * 0.36), -1, 1));
      else set(1);
    };
    const release = () => { if (pointer === null) return; pointer = null; set(0); };
    el.addEventListener('pointerdown', e => {
      if (pointer !== null) return;
      e.preventDefault();
      pointer = e.pointerId;
      try { el.setPointerCapture(pointer); } catch { /* ponteiro já solto */ }
      read(e);
    });
    el.addEventListener('pointermove', e => { if (e.pointerId === pointer && kind !== 'button') read(e); });
    for (const type of ['pointerup', 'pointercancel', 'lostpointercapture']) el.addEventListener(type, e => { if (e.pointerId === pointer) release(); });
    releases.push(release);
  }
  pad('tSteer', 'steer', v => { touch.steer = v; });
  pad('tGas', 'pedal', v => { touch.throttle = v; });
  pad('tBrake', 'pedal', v => { touch.brake = v; });
  pad('tHand', 'button', v => { touch.handbrake = v; });
  pad('tUp', 'button', v => { if (v) shift(1); });
  pad('tDown', 'button', v => { if (v) shift(-1); });

  // ---------------------------------------------------------------- som
  const audio = {
    context: null,
    start() {
      if (this.context) { this.context.resume(); return; }
      const Context = window.AudioContext || window.webkitAudioContext;
      if (!Context) return;
      const ctx = this.context = new Context(), rate = ctx.sampleRate;
      ctx.resume();
      this.master = ctx.createGain();
      this.master.connect(ctx.destination);
      this.volume();
      const buffer = data => { const b = ctx.createBuffer(1, data.length, rate); b.copyToChannel(data, 0); return b; };
      const loop = data => {
        const source = ctx.createBufferSource(), gain = ctx.createGain();
        source.buffer = buffer(data); source.loop = true; gain.gain.value = 0;
        source.connect(gain).connect(this.master); source.start();
        return { rate: source.playbackRate, gain: gain.gain };
      };
      // Harmônicos de meia ordem: 25 Hz a 3000 rpm, um segundo exato por ciclo.
      const engine = (harmonics, drive) => Float32Array.from({ length: rate }, (_, i) => {
        let v = 0;
        harmonics.forEach((h, k) => { v += h * Math.sin(2 * Math.PI * 25 * (k + 1) * i / rate + k * k * 0.9); });
        v *= 0.45 * drive;
        return v / (1 + Math.abs(v)) * 0.8;
      });
      const filtered = (count, bright) => {
        const data = new Float32Array(count);
        let low = 0, peak = 0.001;
        for (let i = 0; i < count; i++) { low += (Math.random() * 2 - 1 - low) * bright; data[i] = low; peak = Math.max(peak, Math.abs(low)); }
        return data.map(v => v * 0.8 / peak);
      };
      const noiseLoop = bright => {
        const fade = rate >> 2, size = rate * 3, raw = filtered(size + fade, bright), data = raw.slice(0, size);
        for (let i = 0; i < fade; i++) data[i] = raw[i] * Math.sqrt(i / fade) + raw[size + i] * Math.sqrt(1 - i / fade);
        return data;
      };
      this.soft = loop(engine([0.25, 0.5, 0.12, 1, 0.08, 0.2, 0, 0.35], 1.1));
      this.hard = loop(engine([0.3, 0.55, 0.3, 1, 0.35, 0.5, 0.3, 0.8, 0.2, 0.35, 0.15, 0.55, 0.1, 0.2, 0.1, 0.35], 2.2));
      this.snow = loop(noiseLoop(0.35));
      this.wind = loop(noiseLoop(0.04));
      const burst = (seconds, bright) => { const d = filtered(Math.floor(seconds * rate), bright); return buffer(d.map((v, i) => v * Math.exp(-6 * i / d.length))); };
      this.thud = burst(0.28, 0.09);
      this.clack = burst(0.09, 0.5);
    },
    volume() { if (this.master) this.master.gain.value = options.sound / 100; },
    hit(sample, gain) {
      if (!this.context || !sample) return;
      const s = this.context.createBufferSource(), g = this.context.createGain();
      s.buffer = sample; g.gain.value = gain; s.connect(g).connect(this.master); s.start();
    },
    notes(pitches, each, gain = 0.25) {
      if (!this.context) return;
      pitches.forEach((f, i) => {
        const o = this.context.createOscillator(), g = this.context.createGain(), t = this.context.currentTime + i * each;
        o.frequency.value = f;
        g.gain.setValueAtTime(0.0001, t);
        g.gain.linearRampToValueAtTime(gain, t + 0.01);
        g.gain.exponentialRampToValueAtTime(0.0001, t + each + 0.25);
        o.connect(g).connect(this.master); o.start(t); o.stop(t + each + 0.3);
      });
    },
    update(car, quiet) {
      if (!this.context) return;
      const now = this.context.currentTime, set = (p, v) => p.setTargetAtTime(v, now, 0.06), box = car.model.box;
      const speed = V.len(car.v), slide = Math.max(...car.model.wheels.map(w => w.slide)), load = box.shifting ? 0.1 : car.throttle, on = quiet ? 0 : 1;
      const pitch = clamp(box.rpm / 3000, 0.3, 2.6);
      this.soft.rate.value = this.hard.rate.value = pitch;
      set(this.soft.gain, on * (0.3 - 0.12 * load));
      set(this.hard.gain, on * (0.04 + 0.34 * load));
      set(this.snow.gain, on * (car.grounded ? clamp01(speed / 40) * 0.12 + clamp01((slide - 1.5) / 10) * 0.4 : 0));
      set(this.snow.rate, 0.75 + clamp01(slide / 14) * 0.5);
      set(this.wind.gain, on * (0.12 + clamp01(speed / 55) * 0.4));
      set(this.wind.rate, 0.8 + clamp01(speed / 55) * 0.7);
    }
  };

  // ---------------------------------------------------------------- estado da corrida
  let state = 'loading', world, car, scene, raceTime = 0, remain = START_SECONDS, countdown = 0, beep = 4, gate = 0;
  let driftScore = 0, driftNow = 0, grace = 0, stuck = 0, messageUntil = 0, view = 0, lastShift = 0, record = false;
  const racing = () => state === 'countdown' || state === 'running';

  function setState(next) {
    state = next;
    $('title').hidden = next !== 'title' && next !== 'loading';
    $('hud').hidden = !racing();
    $('touch').hidden = !racing() || !options.touch;
    $('pause').hidden = next !== 'paused';
    $('result').hidden = next !== 'won' && next !== 'lost';
    document.body.classList.toggle('touching', options.touch);
    if (racing()) document.activeElement?.blur();
    else if (!phone) document.querySelector('.screen:not([hidden]) .go')?.focus({ preventScroll: true });
  }

  function resetRun() {
    raceTime = driftScore = driftNow = grace = stuck = gate = 0;
    remain = START_SECONDS;
    record = false;
    releases.forEach(r => r());
    car.controls = false;
    car.place(GRID);
    scene.clear();
  }
  function goTitle() { resetRun(); refresh(); setState('title'); }
  function startRace() {
    if (!car) return;
    audio.start();
    resetRun();
    countdown = 3.2;
    beep = 4;
    messageUntil = 0;
    setState('countdown');
    scene.snap();
  }
  function togglePause() {
    if (state === 'running') { audio.context?.suspend(); setState('paused'); }
    else if (state === 'paused') { audio.start(); keys.clear(); releases.forEach(r => r()); setState('running'); }
  }
  function shift(direction) {
    if (state !== 'running' || !options.manual) return;
    const box = car.model.box;
    if (direction > 0) box.setGear(box.gear + 1);
    else if (box.gear > 1 || car.speed < 4) box.setGear(box.gear - 1); // sem ré em alta velocidade
  }
  function nextView() { if (racing()) { view = (view + 1) % 3; scene.snap(); } }

  function respawn() {
    if (state !== 'running') return;
    const T = world.track, from = gate ? T.checkpoints[gate - 1] : GRID, sector = T.checkpoints[gate] - from, ahead = repeat(car.distance - from, T.length);
    car.place(ahead < sector ? from + Math.min(ahead, sector - 15) : from);
    driftNow = stuck = 0;
    scene.snap();
  }

  function finish(won) {
    driftScore += driftNow;
    driftNow = 0;
    car.controls = false;
    if (won && (!best || raceTime < best)) { best = raceTime; record = true; store.set('best', best); }
    audio.notes(won ? [523, 659, 784, 1047] : [392, 330, 262], won ? 0.15 : 0.22);
    $('verdict').textContent = won ? 'Chegada!' : 'Tempo esgotado';
    $('medal').textContent = !won ? 'Checkpoints alcançados' : raceTime <= GOLD ? 'Medalha de ouro' : raceTime <= SILVER ? 'Medalha de prata' : raceTime <= BRONZE ? 'Medalha de bronze' : 'Sem medalha desta vez';
    $('final').textContent = won ? clockText(raceTime) : gate + '/' + world.track.checkpoints.length;
    $('details').textContent = (record ? 'Novo recorde!' : best ? 'Melhor tempo: ' + clockText(best) : 'Ainda sem recorde')
      + '\nPontos de drift: ' + Math.round(driftScore)
      + `\nOuro ${clockText(GOLD)}, prata ${clockText(SILVER)}, bronze ${clockText(BRONZE)}`;
    refresh();
    setState(won ? 'won' : 'lost');
  }

  function say(text, seconds, now) { $('message').textContent = text; $('message').classList.remove('big'); messageUntil = now + seconds; }

  function rules(dt, now) {
    raceTime += dt;
    remain -= dt;
    const T = world.track, angle = Math.abs(car.model.drift);
    if (angle > 14 && angle < 110 && car.kmh > 30 && car.grounded >= 2) { driftNow += angle * car.kmh * 0.035 * dt; grace = 0.7; }
    else if ((grace -= dt) <= 0 && driftNow) { if (driftNow > 20) driftScore += driftNow; driftNow = 0; }

    const offset = repeat(car.distance - T.checkpoints[gate] + T.length / 2, T.length) - T.length / 2;
    if (offset >= 0 && offset <= 8 && Math.abs(car.lateral) < 9) {
      gate++;
      if (gate === T.checkpoints.length) { gate--; finish(true); return; }
      remain += GATE_SECONDS;
      audio.notes([659, 880], 0.09, 0.2);
      say(`Checkpoint ${gate}/${T.checkpoints.length}  +${GATE_SECONDS} s`, 1.8, now);
    }
    const lost = (car.up[1] < 0.3 && car.kmh < 12) || Math.abs(car.lateral) > 55;
    stuck = lost ? stuck + dt : 0;
    if (stuck > 1.8) respawn();
    if (remain <= 0) { remain = 0; finish(false); }
  }

  // ---------------------------------------------------------------- menus
  function toggle(what) {
    if (what === 'gearbox') { options.manual = !options.manual; store.set('manual', options.manual); }
    if (what === 'touch') { options.touch = !options.touch; store.set('touch', options.touch); document.body.classList.toggle('touching', options.touch); }
    if (what === 'sound') { options.sound = options.sound >= 100 ? 0 : Math.min(100, options.sound + 20); store.set('sound', options.sound); audio.volume(); }
    refresh();
  }
  function refresh() {
    if (car) car.model.box.manual = options.manual;
    const labels = { gearbox: 'Câmbio: ' + (options.manual ? 'manual' : 'automático'), touch: 'Controles na tela: ' + (options.touch ? 'sim' : 'não'), sound: 'Volume: ' + options.sound + '%' };
    for (const b of document.querySelectorAll('[data-set]')) b.textContent = labels[b.dataset.set];
    for (const id of ['tUp', 'tDown']) $(id).hidden = !options.manual;
    $('mode').textContent = options.manual ? 'Manual' : 'Auto';
    $('record').textContent = best ? 'Seu melhor tempo: ' + clockText(best) : '';
    $('limit').hidden = options.touch;
  }
  for (const b of document.querySelectorAll('[data-set]')) b.onclick = () => toggle(b.dataset.set);
  for (const b of document.querySelectorAll('.again')) b.onclick = startRace;
  for (const b of document.querySelectorAll('.home')) b.onclick = goTitle;
  $('play').onclick = startRace;
  $('resume').onclick = $('pauseBtn').onclick = togglePause;
  $('camBtn').onclick = nextView;
  $('backBtn').onclick = respawn;
  $('full').hidden = !document.fullscreenEnabled;
  $('full').onclick = () => {
    const change = document.fullscreenElement ? document.exitFullscreen() : document.documentElement.requestFullscreen();
    change.catch(() => { $('full').hidden = true; });
  };
  refresh();

  // ---------------------------------------------------------------- gráficos
  // A Unity usa eixos canhotos e o three.js destros: o x é espelhado só aqui.
  const T3 = window.THREE;

  function createScene() {
    const canvas = $('view'), renderer = new T3.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
    let ratio = Math.min(devicePixelRatio || 1, phone ? 1.5 : 2);
    renderer.shadowMap.enabled = true;
    renderer.shadowMap.type = T3.PCFShadowMap;
    const root = new T3.Scene(), color = c => new T3.Color().setRGB(...c, T3.SRGBColorSpace);
    root.fog = new T3.FogExp2(color(C.horizon), 0.0021);
    const camera = new T3.PerspectiveCamera(60, 1, 0.15, 1900);

    const toSun = new T3.Vector3(-0.72, 0.52, 0.42).normalize();
    const sun = new T3.DirectionalLight(color([1, 0.886, 0.722]), 3);
    sun.castShadow = true;
    sun.shadow.mapSize.setScalar(phone ? 1024 : 2048);
    sun.shadow.normalBias = 0.05;
    Object.assign(sun.shadow.camera, { left: -48, right: 48, top: 48, bottom: -48, near: 1, far: 260 });
    root.add(sun, sun.target, new T3.HemisphereLight(color([0.66, 0.78, 0.92]), color([0.62, 0.72, 0.82]), 1.8));

    const sky = new T3.Mesh(new T3.SphereGeometry(1500, 24, 12), new T3.ShaderMaterial({
      side: T3.BackSide, depthWrite: false, fog: false,
      uniforms: { top: { value: color(C.sky) }, horizon: { value: color(C.horizon) }, sun: { value: toSun } },
      vertexShader: 'varying vec3 d; void main(){ d = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }',
      fragmentShader: `uniform vec3 top, horizon, sun; varying vec3 d;
        void main(){ vec3 n = normalize(d); float s = max(dot(n, sun), 0.0);
          vec3 c = mix(horizon, top, pow(clamp(n.y * 1.4, 0.0, 1.0), 0.65)) + vec3(1.0, .76, .48) * (pow(s, 12.0) * .18 + smoothstep(.9988, .9994, s));
          gl_FragColor = vec4(c, 1.0);
          #include <colorspace_fragment>
        }`
    }));
    root.add(sky);

    // Grão da neve: textura de ruído repetida pelo chão.
    const grain = document.createElement('canvas');
    grain.width = grain.height = 128;
    const g2 = grain.getContext('2d'), pixels = g2.createImageData(128, 128);
    for (let i = 0; i < 128 * 128; i++) {
      const v = 238 + 11 * noise((i % 128) / 7, Math.floor(i / 128) / 7) + 9 * (hash(i, 3) - 0.5);
      pixels.data.set([v, v, v + 3, 255], i * 4);
    }
    g2.putImageData(pixels, 0, 0);
    const texture = new T3.CanvasTexture(grain);
    texture.wrapS = texture.wrapT = T3.MirroredRepeatWrapping;
    texture.colorSpace = T3.SRGBColorSpace;
    texture.anisotropy = 4;

    const geometry = (m, ground) => {
      const n = m.position.length, p = new Float32Array(m.position), q = new Float32Array(m.normal), c = new Float32Array(n), index = new Uint32Array(m.index), one = new T3.Color();
      for (let i = 0; i < n; i += 3) {
        p[i] = -p[i]; q[i] = -q[i];
        one.setRGB(m.color[i], m.color[i + 1], m.color[i + 2], T3.SRGBColorSpace).toArray(c, i);
      }
      for (let i = 0; i < index.length; i += 3) [index[i + 1], index[i + 2]] = [index[i + 2], index[i + 1]];
      const geo = new T3.BufferGeometry();
      geo.setAttribute('position', new T3.BufferAttribute(p, 3));
      geo.setAttribute('normal', new T3.BufferAttribute(q, 3));
      geo.setAttribute('color', new T3.BufferAttribute(c, 3));
      if (ground) {
        const uv = new Float32Array(n / 3 * 2);
        for (let i = 0; i < n / 3; i++) { uv[i * 2] = p[i * 3] / 5; uv[i * 2 + 1] = p[i * 3 + 2] / 5; }
        geo.setAttribute('uv', new T3.BufferAttribute(uv, 2));
      }
      geo.setIndex(new T3.BufferAttribute(index, 1));
      return geo;
    };
    const add = (m, material, cast, receive, parent = root) => {
      const mesh = new T3.Mesh(geometry(m, material === snowMat), material);
      mesh.castShadow = cast; mesh.receiveShadow = receive;
      parent.add(mesh);
      return mesh;
    };
    const snowMat = new T3.MeshStandardMaterial({ vertexColors: true, map: texture, roughness: 0.75 });
    const matte = new T3.MeshLambertMaterial({ vertexColors: true });
    const paint = new T3.MeshStandardMaterial({ vertexColors: true, roughness: 0.38 });
    const lamp = new T3.MeshBasicMaterial({ vertexColors: true });
    world.terrain.forEach(m => add(m, snowMat, false, true));
    world.road.forEach(m => add(m, snowMat, false, true));
    world.forest.forEach(m => add(m, matte, true, false));
    add(world.props, matte, true, true);
    add(world.mountains, new T3.MeshBasicMaterial({ vertexColors: true, fog: false }), false, false);

    const body = new T3.Group(), wheels = [];
    root.add(body);
    add(buildCarBody(), paint, true, true, body);
    add(buildBrakeLights(), lamp, false, false, body);
    const wheelMesh = buildWheel();
    HUBS.forEach(h => {
      const pivot = new T3.Group();
      pivot.position.set(-h[0], h[1], h[2]);
      add(wheelMesh, paint, true, true, pivot);
      body.add(pivot);
      wheels.push(pivot);
    });

    // Neve jogada pelas rodas e neve caindo.
    const points = (count, size) => {
      const geo = new T3.BufferGeometry(), p = new Float32Array(count * 3), look = new Float32Array(count * 2);
      geo.setAttribute('position', new T3.BufferAttribute(p, 3).setUsage(T3.DynamicDrawUsage));
      geo.setAttribute('look', new T3.BufferAttribute(look, 2).setUsage(T3.DynamicDrawUsage)); // tamanho, opacidade
      const mesh = new T3.Points(geo, new T3.ShaderMaterial({
        transparent: true, depthWrite: false, uniforms: { scale: size },
        vertexShader: `attribute vec2 look; uniform float scale; varying float a;
          void main(){ vec4 v = modelViewMatrix * vec4(position, 1.0); a = look.y * smoothstep(0.3, 1.5, -v.z); gl_PointSize = min(look.x * scale / max(-v.z, 0.1), 220.0); gl_Position = projectionMatrix * v; }`,
        fragmentShader: `varying float a; void main(){ vec2 p = gl_PointCoord * 2.0 - 1.0; float s = max(1.0 - dot(p, p), 0.0); gl_FragColor = vec4(.95, .97, 1.0, a * s * s); }`
      }));
      mesh.frustumCulled = false;
      root.add(mesh);
      return { p, look, flush() { geo.attributes.position.needsUpdate = geo.attributes.look.needsUpdate = true; } };
    };
    const scale = { value: 600 }, SPRAY = 700, FALL = phone ? 700 : 1300;
    const spray = points(SPRAY, scale), fall = points(FALL, scale);
    const puffs = Array.from({ length: SPRAY }, () => ({ life: 0, total: 1, v: [0, 0, 0], size: 0, alpha: 0 }));
    let nextPuff = 0;
    const debt = [0, 0, 0, 0];
    for (let i = 0; i < FALL; i++) {
      fall.p.set([Math.random() * 60, Math.random() * 24, Math.random() * 60], i * 3);
      fall.look.set([0.05 + Math.random() * 0.06, 0.9], i * 2);
    }

    // Marcas de pneu em um anel fixo de segmentos.
    const SEGMENTS = 1400, tp = new Float32Array(SEGMENTS * 12), tc = new Float32Array(SEGMENTS * 16), ti = [];
    for (let i = 0; i < SEGMENTS; i++) { const v = i * 4; ti.push(v, v + 1, v + 2, v, v + 2, v + 3); }
    const tracks = new T3.BufferGeometry();
    tracks.setAttribute('position', new T3.BufferAttribute(tp, 3).setUsage(T3.DynamicDrawUsage));
    tracks.setAttribute('color', new T3.BufferAttribute(tc, 4).setUsage(T3.DynamicDrawUsage));
    tracks.setIndex(ti);
    const trackMesh = new T3.Mesh(tracks, new T3.MeshBasicMaterial({ vertexColors: true, transparent: true, depthWrite: false, side: T3.DoubleSide, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }));
    trackMesh.frustumCulled = false;
    root.add(trackMesh);
    const rutColor = color(C.rut).multiplyScalar(0.7).toArray();
    let segment = 0;
    const last = [null, null, null, null];

    // Câmera, em coordenadas da Unity.
    let heading = [0, 0, 1], eye = [0, 0, 0], orbit = 0.6, shake = 0, fov = 60;
    car.onImpact = force => { shake = Math.max(shake, clamp01(force / 14)); audio.hit(audio.thud, clamp01(force / 12)); };
    const flat = v => { const l = Math.hypot(v[0], v[2]); return l > 0.1 ? [v[0] / l, 0, v[2] / l] : heading; };
    const chase = p => V.add(V.mad(p, heading, view === 1 ? -8.6 : -5.6), [0, view === 1 ? 3.4 : 2.15, 0]);
    const place = (from, to, up = [0, 1, 0]) => {
      camera.up.set(-up[0], up[1], up[2]);
      camera.position.set(-from[0], from[1], from[2]);
      camera.lookAt(-to[0], to[1], to[2]);
    };
    const pose = { p: [0, 0, 0], q: [0, 0, 0, 1] };

    function moveCamera(dt) {
      const p = pose.p, speed = V.len(car.v);
      let target = lerp(60, 78, speed / 50);
      if (!racing() && state !== 'paused') {
        if (!calm) orbit += dt * 0.09;
        target = 50;
        const far = camera.aspect > 1.1 ? 6.4 : 8.4, around = [Math.sin(orbit) * far, 1.7, Math.cos(orbit) * far], from = V.add(p, around);
        from[1] = Math.max(from[1], world.ground(from[0], from[2]).y + 0.7);
        // O carro fica à direita dos menus em telas largas e entre o título e os botões nas estreitas.
        const side = camera.aspect > 1.1 ? Math.min(2.2, camera.aspect) : 0, right = [Math.cos(orbit), 0, -Math.sin(orbit)];
        place(from, V.add(V.mad(p, right, side), [0, camera.aspect > 1.1 ? 0.8 : 0.55, 0]));
      } else if (view === 2) {
        const from = V.add(p, car.rotate([0, 1.28, 0.45]));
        place(from, V.add(from, V.mad(V.mul(car.forward, 10), car.up, -0.7)), car.up);
        target += 4;
      } else {
        const wanted = flat(V.add(V.mul(flat(car.forward), car.speed > 4 ? 0.4 : 1), V.mul(flat(car.v), car.speed > 4 ? 0.6 : 0)));
        heading = flat(V.mad(heading, V.sub(wanted, heading), 1 - Math.exp(-5.5 * dt)));
        eye = V.mad(eye, V.sub(chase(p), eye), 1 - Math.exp(-16 * dt));
        eye[1] = Math.max(eye[1], world.ground(eye[0], eye[2]).y + 0.7);
        place(eye, V.add(V.mad(p, heading, 2.5), [0, 1.15, 0]));
      }
      shake = Math.max(0, shake - dt * 2.2);
      if (!calm && racing()) {
        const amount = (shake * shake * 2.5 + clamp01(speed / 55) * 0.05) / DEG, t = performance.now() / 43;
        camera.rotateX(noise(t, 0.3) * amount);
        camera.rotateY(noise(0.7, t) * amount);
      }
      if (camera.aspect < 1) target += (1 - camera.aspect) * 24;
      fov += (target - fov) * (1 - Math.exp(-6 * dt));
      camera.fov = fov;
      camera.updateProjectionMatrix();
      scale.value = canvas.height / (2 * Math.tan(fov / 2 / DEG));
    }

    function wheelEffects(dt) {
      const speed = V.len(car.v), rnd = k => (Math.random() * 2 - 1) * k;
      car.model.wheels.forEach((w, i) => {
        if (!w.grounded) { last[i] = null; return; }
        const amount = clamp01((w.slide - 1) / 9) + clamp01(speed / 45) * 0.25 + (car.deep[i] ? clamp01(speed / 15) * 0.7 : 0);
        debt[i] = Math.min(debt[i] + amount * 75 * dt, 8);
        for (; debt[i] >= 1; debt[i]--) {
          const n = nextPuff = (nextPuff + 1) % SPRAY, f = puffs[n], c = car.contact[i], back = -clamp(w.omega * RADIUS - car.speed, -3, 9) * 0.35;
          f.total = f.life = 0.45 + Math.random() * 0.65;
          f.v = V.add(V.mad(V.mul(car.v, 0.45), car.forward, back), [rnd(1.1), 0.8 + Math.random() * 1.8, rnd(1.1)]);
          f.size = (0.35 + Math.random() * 0.75) * (0.7 + 0.5 * amount);
          f.alpha = clamp01(0.25 + amount * 0.45);
          spray.p.set([-(c[0] + rnd(0.12)), c[1] + 0.08, c[2] + rnd(0.12)], n * 3);
        }
        if (speed < 0.7) { last[i] = null; return; }
        const p = V.mad(car.contact[i], car.normal[i], 0.03), old = last[i], step = old ? V.sub(p, old.p) : car.v, l = V.len(step);
        if (old && l < 0.35) return;
        const side = V.mul(V.norm(V.cross(car.normal[i], step)), 0.13), alpha = clamp01(0.18 + (w.slide - 1.5) / 9) * 0.75;
        const now = { p, a: V.sub(p, side), b: V.add(p, side), alpha };
        if (old && l < 5) {
          [old.a, old.b, now.b, now.a].forEach((v, k) => {
            tp.set([-v[0], v[1], v[2]], (segment * 4 + k) * 3);
            tc.set([...rutColor, k < 2 ? old.alpha : alpha], (segment * 4 + k) * 4);
          });
          segment = (segment + 1) % SEGMENTS;
          tracks.attributes.position.needsUpdate = tracks.attributes.color.needsUpdate = true;
        }
        last[i] = now;
      });
    }

    function moveSnow(dt) {
      puffs.forEach((f, i) => {
        if (f.life <= 0) { spray.look[i * 2 + 1] = 0; return; }
        f.life -= dt;
        f.v[1] -= 5.4 * dt;
        spray.p[i * 3] -= f.v[0] * dt;
        spray.p[i * 3 + 1] += f.v[1] * dt;
        spray.p[i * 3 + 2] += f.v[2] * dt;
        const age = 1 - Math.max(0, f.life) / f.total;
        spray.look[i * 2] = f.size * (0.35 + 0.65 * age);
        spray.look[i * 2 + 1] = f.alpha * (1 - age);
      });
      spray.flush();
      // Os flocos moram em uma caixa que acompanha a câmera.
      const c = camera.position, wrap = (v, o, s) => o - s / 2 + repeat(v - o + s / 2, s);
      for (let i = 0; i < FALL * 3; i += 3) {
        fall.p[i] = wrap(fall.p[i] + (0.5 + (i % 7) * 0.12) * dt, c.x, 60);
        fall.p[i + 1] = wrap(fall.p[i + 1] - (1.5 + (i % 11) * 0.1) * dt, c.y, 24);
        fall.p[i + 2] = wrap(fall.p[i + 2] + ((i % 5) * 0.2 - 0.4) * dt, c.z, 60);
      }
      fall.flush();
    }

    function resize() {
      const w = canvas.clientWidth || innerWidth, h = canvas.clientHeight || innerHeight;
      renderer.setPixelRatio(ratio);
      renderer.setSize(w, h, false);
      camera.aspect = w / h;
    }
    addEventListener('resize', resize);
    resize();

    let slow = 0;
    return {
      snap() { heading = flat(car.forward); eye = chase(car.position); shake = 0; },
      clear() {
        tc.fill(0);
        tracks.attributes.color.needsUpdate = true;
        last.fill(null);
        puffs.forEach(f => { f.life = 0; });
      },
      draw(dt, previous, t) {
        // Interpola entre os dois últimos passos da física.
        const now = car.position;
        pose.p = V.mad(previous.p, V.sub(now, previous.p), t);
        const sign = previous.q.reduce((s, v, i) => s + v * car.q[i], 0) < 0 ? -1 : 1;
        const q = previous.q.map((v, i) => v * (1 - t) + car.q[i] * t * sign);
        body.position.set(-pose.p[0], pose.p[1], pose.p[2]);
        body.quaternion.set(q[0], -q[1], -q[2], q[3]).normalize(); // espelhado em x
        wheels.forEach((w, i) => {
          w.position.y = HUBS[i][1] + car.hub[i];
          w.rotation.order = 'YXZ';
          w.rotation.set(car.spin[i], i < 2 ? -car.model.steer / DEG : 0, 0);
        });
        lamp.color.setScalar(car.brake > 0.05 || car.model.box.gear < 0 ? 2 : 0.35);
        if (state !== 'paused') { wheelEffects(dt); moveSnow(dt); }
        moveCamera(dt);
        sky.position.copy(camera.position);
        sun.target.position.copy(body.position);
        sun.position.copy(body.position).addScaledVector(toSun, 130);
        renderer.render(root, camera);

        // Aparelho lento: reduz a resolução aos poucos e, por fim, as sombras.
        slow = clamp(slow + (dt > 0.028 ? 1 : -0.5), 0, 60);
        if (slow === 60 && racing()) {
          slow = 0;
          if (ratio > 0.8) { ratio = Math.max(0.75, ratio * 0.8); resize(); }
          else if (sun.castShadow) sun.castShadow = false;
        }
      }
    };
  }

  // ---------------------------------------------------------------- painel
  let mapLine, mapScale;
  function drawMap() {
    const g = $('map').getContext('2d'), S = world.track.samples;
    if (!mapLine) {
      const xs = S.map(s => s.x), zs = S.map(s => s.z), x0 = Math.min(...xs), x1 = Math.max(...xs), z0 = Math.min(...zs), z1 = Math.max(...zs);
      const k = 200 / Math.max(x1 - x0, z1 - z0);
      mapScale = (x, z) => [120 + (x - (x0 + x1) / 2) * k, 120 - (z - (z0 + z1) / 2) * k];
      mapLine = new Path2D();
      S.forEach((s, i) => mapLine[i ? 'lineTo' : 'moveTo'](...mapScale(s.x, s.z)));
      mapLine.closePath();
    }
    g.clearRect(0, 0, 240, 240);
    g.lineWidth = 7; g.strokeStyle = '#f5f5f0';
    g.stroke(mapLine);
    const dot = (p, r, c) => { g.fillStyle = c; g.beginPath(); g.arc(...mapScale(p[0], p[2]), r, 0, 7); g.fill(); };
    dot(world.track.at(world.track.checkpoints[gate]).position, 9, '#ffb81c');
    dot(car.position, 11, '#d9281e');
  }

  const text = (id, value) => { const el = $(id); if (el.textContent !== value) el.textContent = value; };
  function drawHud(now) {
    const box = car.model.box, T = world.track;
    text('time', clockText(raceTime));
    text('best', best ? 'Melhor ' + clockText(best) : 'Ouro ' + clockText(GOLD));
    text('gates', `Checkpoint ${gate}/${T.checkpoints.length}`);
    text('remain', remain.toFixed(1));
    $('left').classList.toggle('low', remain < 10);
    text('gear', box.gear < 0 ? 'R' : box.gear ? String(box.gear) : 'N');
    text('speed', String(Math.round(car.kmh)));
    const tach = $('tach'), hot = box.rpm > 6400;
    tach.setAttribute('stroke-dasharray', `${(clamp01(box.rpm / 7500) * 300).toFixed(1)} 400`);
    tach.setAttribute('stroke', hot ? '#d9281e' : '#14181c');
    $('gas').style.transform = `scaleY(${clamp01(car.throttle).toFixed(3)})`;
    $('limit').style.bottom = `calc(${limit * 100}% - 5px)`;
    text('gasText', Math.round(limit * 100) + '%');
    text('drift', driftNow > 20 ? 'Drift ' + Math.round(driftNow) : '');
    if (state === 'countdown') { $('message').classList.add('big'); text('message', countdown > 3 ? '' : String(Math.ceil(countdown))); }
    else if (now > messageUntil) text('message', '');
    drawMap();
  }

  // ---------------------------------------------------------------- laço principal
  let before = 0, rest = 0;
  const previous = { p: [0, 0, 0], q: [0, 0, 0, 1] };
  function frame(ms) {
    requestAnimationFrame(frame);
    const now = ms / 1000, dt = Math.min(0.1, Math.max(0, now - before));
    before = now;
    readInput(dt);
    if (state === 'countdown') {
      countdown -= dt;
      const n = Math.ceil(countdown);
      if (n < beep && n <= 3) { beep = n; audio.notes([n > 0 ? 440 : 880], n > 0 ? 0.1 : 0.35, 0.35); }
      if (countdown <= 0) { car.controls = true; setState('running'); say('Vai!', 0.9, now); }
    }
    if (state !== 'paused') {
      rest += dt;
      while (rest >= DT) {
        rest -= DT;
        previous.p = car.position;
        previous.q = car.q;
        car.step(DT, input);
        if (state === 'running') rules(DT, now);
      }
      if (car.model.box.shifts !== lastShift) { lastShift = car.model.box.shifts; audio.hit(audio.clack, 0.3); }
      audio.update(car, state === 'won' || state === 'lost');
    }
    // Ao recolocar o carro, não desenha o salto.
    if (V.len(V.sub(car.position, previous.p)) > 3) { previous.p = car.position; previous.q = car.q; }
    scene.draw(dt, previous, state === 'paused' ? 1 : rest / DT);
    if (racing()) drawHud(now);
  }

  function boot() {
    try {
      if (!T3) throw new Error('A biblioteca 3D não carregou. Verifique a internet e recarregue a página.');
      world = new World();
      car = new Car(world);
      scene = createScene();
    } catch (error) {
      console.error(error);
      $('play').textContent = 'Não foi possível abrir';
      $('lead').textContent = T3 && !scene ? 'Este navegador não conseguiu abrir gráficos 3D (WebGL). Atualize-o ou tente outro.' : error.message;
      return;
    }
    $('play').disabled = false;
    $('play').textContent = 'Correr';
    goTitle();
    requestAnimationFrame(ms => { before = ms / 1000; frame(ms); });
  }
  // Deixa o título aparecer antes de montar o cenário.
  requestAnimationFrame(() => setTimeout(boot, 30));
}
