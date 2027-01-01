// Som no navegador: destrava o áudio no iPhone e toca a trilha.
(function () {
  "use strict";
  var contexts = [], Native = window.AudioContext || window.webkitAudioContext;

  // O jogo tenta ligar o som no início do toque, e o iPhone só aceita quando o dedo solta. Por isso guardamos cada
  // saída de som criada na página para religar no momento certo, também depois de ligação, alarme ou troca de app.
  var own = false;
  if (Native && window.Proxy) {
    var Wrapped = new Proxy(Native, { construct: function (T, args) { var c = new T(...args); contexts.push(c); if (!own) master(c); return c; } });
    window.AudioContext = Wrapped;
    if (window.webkitAudioContext) window.webkitAudioContext = Wrapped;
  }

  // ---------------------------------------------------------------- saída do jogo
  // A Unity não tem filtros nem mesa de som na Web, mas o navegador tem: todo som do jogo passa por aqui antes do alto-falante.
  // Filtro: some com o agudo quando a câmera está dentro do carro. Limitador: segura os picos de motor, batida e trovão juntos.
  var bus = null;
  function master(c) {
    try {
      var real = c.destination, entry = c.createGain(), glass = c.createBiquadFilter(), limit = c.createDynamicsCompressor(), out = c.createGain();
      glass.type = "lowpass";
      glass.frequency.value = Math.min(20000, c.sampleRate * 0.45);
      glass.Q.value = 0.5;
      limit.threshold.value = -10;
      limit.knee.value = 8;
      limit.ratio.value = 12;
      limit.attack.value = 0.003;
      limit.release.value = 0.16;
      // O limitador do navegador aumenta o volume sozinho; este ganho desfaz quase tudo.
      out.gain.value = 0.74;
      entry.connect(glass); glass.connect(limit); limit.connect(out); out.connect(real);
      Object.defineProperty(c, "destination", { configurable: true, get: function () { return entry; } });
      bus = { c: c, glass: glass, limit: limit, top: glass.frequency.value, amount: 0 };
    } catch (e) { bus = null; }
  }
  window.rallySom = {
    // 0 = de fora, 1 = vidros fechados. O ouvido percebe frequência em escala: o corte desce por oitavas.
    abafar: function (v) {
      if (!bus) return;
      bus.amount = Math.max(0, Math.min(1, v));
      bus.glass.frequency.setTargetAtTime(bus.top * Math.pow(1500 / bus.top, bus.amount), bus.c.currentTime, 0.03);
    },
    estado: function () { return bus ? { corte: bus.glass.frequency.value, reducao: bus.limit.reduction, abafado: bus.amount } : null; }
  };

  var apple = /iP(hone|ad|od)/.test(navigator.userAgent) || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);
  // Toca mesmo com a chave lateral no silencioso (iOS 16.4 ou mais novo).
  try { if (navigator.audioSession) navigator.audioSession.type = "playback"; } catch (e) {}
  var silent = null;
  function oldPhone() {
    // iOS antigo: um som mudo em repetição tem o mesmo efeito.
    if (!apple || navigator.audioSession) return;
    if (!silent) {
      silent = document.createElement("audio");
      silent.setAttribute("playsinline", "");
      silent.loop = true;
      silent.src = quiet();
    }
    if (silent.paused) silent.play().catch(function () {});
  }
  function quiet() {
    var n = 4000, b = new Uint8Array(44 + n), v = new DataView(b.buffer), put = function (o, s) { for (var i = 0; i < s.length; i++) b[o + i] = s.charCodeAt(i); };
    put(0, "RIFF"); v.setUint32(4, 36 + n, true); put(8, "WAVEfmt "); v.setUint32(16, 16, true); v.setUint16(20, 1, true); v.setUint16(22, 1, true);
    v.setUint32(24, 8000, true); v.setUint32(28, 8000, true); v.setUint16(32, 1, true); v.setUint16(34, 8, true); put(36, "data"); v.setUint32(40, n, true);
    b.fill(128, 44);
    return URL.createObjectURL(new Blob([b], { type: "audio/wav" }));
  }

  function wake() {
    contexts.forEach(function (c) { if (c.state !== "running" && c.state !== "closed") { try { var p = c.resume(); if (p) p.catch(function () {}); } catch (e) {} } });
    oldPhone();
    if (music.on) music.play();
  }
  ["touchend", "pointerup", "mousedown", "click", "keydown"].forEach(function (n) { window.addEventListener(n, wake, { capture: true, passive: true }); });

  // ---------------------------------------------------------------- trilha
  var tracks = ["asfalto-quente", "neon-na-chuva", "fronteira", "madrugada"], order = [], fails = 0;
  var music = { on: false, level: 0.45, player: null, gain: null };
  music.build = function () {
    if (music.player) return;
    var a = music.player = document.createElement("audio");
    a.setAttribute("playsinline", "");
    a.preload = "auto";
    a.addEventListener("ended", next);
    a.addEventListener("playing", function () { fails = 0; });
    a.addEventListener("error", function () { if (++fails < tracks.length) setTimeout(next, 1500); });
    // No iPhone audio.volume não muda nada: o volume passa pelo WebAudio.
    try {
      // A música fica fora do filtro: é a trilha, não o som do mundo.
      own = true;
      var c = new window.AudioContext();
      own = false;
      music.gain = c.createGain();
      c.createMediaElementSource(a).connect(music.gain);
      music.gain.connect(c.destination);
      if (c.state !== "running") c.resume().catch(function () {});
    } catch (e) { own = false; music.gain = null; }
    apply();
    next();
  };
  music.play = function () {
    if (music.level <= 0.001 || document.hidden) return;
    if (!music.player) { music.build(); return; }
    if (music.player.paused && fails < tracks.length) music.player.play().catch(function () {});
  };
  function apply() {
    if (!music.player) return;
    // O ouvido percebe volume em curva; o quadrado deixa a barra natural.
    var v = music.level * music.level * 0.9;
    if (music.gain) music.gain.gain.value = v; else music.player.volume = v;
  }
  function next() {
    if (!order.length) {
      var last = music.track;
      order = tracks.slice().sort(function () { return Math.random() - 0.5; });
      if (order[0] === last) order.push(order.shift());
    }
    music.track = order.shift();
    music.player.src = "musica/" + music.track + ".mp3";
    if (music.on && !document.hidden && music.level > 0.001) music.player.play().catch(function () {});
  }
  window.rallyMusica = {
    comecar: function () { music.on = true; music.play(); },
    volume: function (v) {
      music.level = Math.max(0, Math.min(1, v));
      apply();
      if (music.level <= 0.001) { if (music.player) music.player.pause(); } else if (music.on) music.play();
    },
    proxima: function () { if (music.player) next(); else if (music.on) music.play(); },
    estado: function () { return { faixa: music.track, tocando: !!music.player && !music.player.paused, tempo: music.player ? music.player.currentTime : 0, saidas: contexts.map(function (c) { return c.state; }) }; }
  };
  document.addEventListener("visibilitychange", function () {
    if (document.hidden) { if (music.player) music.player.pause(); if (silent) silent.pause(); } else wake();
  });
})();
