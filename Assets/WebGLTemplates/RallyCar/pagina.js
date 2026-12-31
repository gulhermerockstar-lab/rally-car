// Página do jogo: carrega o build, tela cheia, trava na horizontal e dicas para o celular.
(function () {
  "use strict";
  var $ = function (id) { return document.getElementById(id); };
  var canvas = $("unity-canvas"), touch = window.matchMedia("(pointer: coarse)").matches && navigator.maxTouchPoints > 0;
  var installed = window.matchMedia("(display-mode: standalone), (display-mode: fullscreen)").matches || navigator.standalone === true;
  var root = document.documentElement;
  var request = root.requestFullscreen || root.webkitRequestFullscreen;

  // Chamada pelo botão JOGAR e pelo jogo ao iniciar a corrida. Só funciona logo depois de um toque.
  window.rallyFullscreen = function () {
    if (!touch || !request || document.fullscreenElement || document.webkitFullscreenElement) return;
    Promise.resolve(request.call(root, { navigationUI: "hide" })).then(function () {
      if (screen.orientation && screen.orientation.lock) return screen.orientation.lock("landscape");
    }).catch(function () { /* iPhone não permite: o aviso "Gire o celular" resolve */ });
  };

  function hint(text) { $("dica").textContent = text; $("dica").hidden = false; }
  function fail(text) {
    $("estado").textContent = text;
    $("barra").hidden = true;
    $("jogar").hidden = true;
    $("inicio").hidden = false;
  }

  // O jogo avisa quando o cenário terminou de ser montado.
  window.rallyReady = function () {
    if (!$("estado").dataset.erro) {
      $("estado").textContent = "Pronto";
      $("barra").hidden = true;
      $("jogar").hidden = false;
      $("jogar").focus({ preventScroll: true });
      if (touch && !request && !installed) hint("Para jogar em tela cheia no iPhone: toque em Compartilhar e depois em Adicionar à Tela de Início.");
    }
  };

  $("jogar").addEventListener("click", function () {
    window.rallyFullscreen();
    $("inicio").hidden = true;
    canvas.focus();
  });

  // Evita zoom, menu de contexto e rolagem durante o jogo.
  ["contextmenu", "gesturestart", "dblclick"].forEach(function (n) { document.addEventListener(n, function (e) { e.preventDefault(); }); });
  window.addEventListener("keydown", function (e) {
    if (["Space", "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight"].indexOf(e.code) >= 0 && e.target === canvas) e.preventDefault();
  });

  var gl = document.createElement("canvas").getContext("webgl2");
  if (!gl) { $("estado").dataset.erro = "1"; fail("Este navegador não tem WebGL 2. Atualize o navegador ou use o Chrome ou o Safari mais recente."); return; }

  var build = window.rallyBuild, config = build.config;
  // Telas de celular têm pixels demais: limitar a densidade é o que mais ajuda o desempenho.
  config.devicePixelRatio = Math.min(window.devicePixelRatio || 1, touch ? 1.5 : 2);
  config.matchWebGLToCanvasSize = true;
  config.showBanner = function (message, type) {
    if (type !== "error") { console.warn(message); return; }
    $("estado").dataset.erro = "1";
    fail("Não foi possível abrir o jogo. Recarregue a página. Detalhe: " + message);
  };

  var script = document.createElement("script");
  script.src = build.loader;
  script.onerror = function () { config.showBanner("arquivo do jogo não encontrado (" + build.loader + ")", "error"); };
  script.onload = function () {
    createUnityInstance(canvas, config, function (p) {
      $("nivel").style.width = Math.round(p * 100) + "%";
      $("estado").textContent = p < 0.9 ? "Carregando " + Math.round(p * 100) + "%" : "Montando a pista";
    }).then(function (instance) { window.rallyInstance = instance; })
      .catch(function (e) { config.showBanner(String(e && e.message || e), "error"); });
  };
  document.body.appendChild(script);
})();
