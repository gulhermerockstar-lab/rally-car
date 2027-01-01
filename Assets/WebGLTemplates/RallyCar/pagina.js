// Página do jogo: carrega o build, tela cheia, trava na horizontal e dicas para o celular.
(function () {
  "use strict";
  var $ = function (id) { return document.getElementById(id); };
  var canvas = $("unity-canvas"), touch = window.matchMedia("(pointer: coarse)").matches && navigator.maxTouchPoints > 0;
  var installed = window.matchMedia("(display-mode: standalone), (display-mode: fullscreen)").matches || navigator.standalone === true;
  var root = document.documentElement;
  var request = root.requestFullscreen || root.webkitRequestFullscreen;

  function active() { return !!(document.fullscreenElement || document.webkitFullscreenElement); }
  function lock() {
    // Só funciona em tela cheia e só no Android; nos outros o aviso "Gire o celular" resolve.
    if (touch && screen.orientation && screen.orientation.lock) return screen.orientation.lock("landscape").catch(function () {});
  }
  // O navegador só permite tela cheia logo depois de um toque. Se recusar, tenta de novo quando o dedo soltar.
  function enter(again) {
    if (!request || active()) return;
    var p;
    try { p = request.call(root, { navigationUI: "hide" }); } catch (e) { p = Promise.reject(e); }
    Promise.resolve(p).then(lock).catch(function () {
      if (!again) return;
      var once = function () { window.removeEventListener("pointerup", once, true); window.removeEventListener("keyup", once, true); enter(false); };
      window.addEventListener("pointerup", once, true);
      window.addEventListener("keyup", once, true);
    });
  }
  window.rallyScreenMode = function () { return active() ? 2 : installed ? 3 : request ? 1 : 0; };
  window.rallyEnterRace = function () { if (touch && !installed) enter(false); };
  window.rallyToggleFullscreen = function () {
    if (active()) (document.exitFullscreen || document.webkitExitFullscreen).call(document);
    else enter(true);
  };

  function hint(text) { $("dica").textContent = text; $("dica").hidden = false; }
  // Dicas enquanto baixa: uma a cada 5 segundos.
  var tips = touch ? ["Arraste um dedo fora dos botões para olhar em volta.", "Os botões podem mudar de lugar e de tamanho em Opções, Controles.", "Com uma conta, moedas, carros e controles aparecem em qualquer aparelho.", "Crie uma sala em Online e passe o código para os amigos."]
    : ["W acelera, S freia, A e D viram e Espaço puxa o freio de mão.", "C troca a câmera e M abre o mapa no mundo aberto.", "O jogo aceita controle: RT acelera e LT freia.", "Com uma conta, moedas, carros e controles aparecem em qualquer aparelho.", "Crie uma sala em Online e passe o código para os amigos."];
  // O index.html só muda com um build novo (.github/workflows/web.yml): sem o lugar das dicas, a página segue sem elas.
  var tip = 0, line = $("sugestao") || document.createElement("p"), turning = setInterval(next, 5000);
  function next() { line.textContent = tips[tip++ % tips.length]; }
  function quiet() { clearInterval(turning); line.hidden = true; }
  next();
  function fail(text) {
    quiet();
    $("estado").textContent = text;
    $("barra").hidden = true;
    $("jogar").hidden = true;
    $("inicio").hidden = false;
  }

  // O jogo avisa quando o cenário terminou de ser montado.
  window.rallyReady = function () {
    if (window.rallyOnline) window.rallyOnline.jogoPronto();
    if (!$("estado").dataset.erro) {
      $("estado").textContent = "Tudo pronto. Boa corrida!";
      quiet();
      $("barra").hidden = true;
      $("jogar").hidden = false;
      $("jogar").focus({ preventScroll: true });
      if (touch && !request && !installed) hint("Tela cheia no iPhone: toque em Compartilhar e depois em Adicionar à Tela de Início. Abra o jogo pelo ícone novo.");
    }
  };

  $("jogar").addEventListener("click", function () {
    window.rallyEnterRace();
    if (window.rallyMusica) window.rallyMusica.comecar();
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
  // Textos nítidos até o dobro de pontos; o 3D usa menos (GraphicsQuality), que é o que pesa no celular.
  config.devicePixelRatio = Math.min(window.devicePixelRatio || 1, 2);
  config.matchWebGLToCanvasSize = true;
  config.showBanner = function (message, type) {
    if (type !== "error") { console.warn(message); return; }
    $("estado").dataset.erro = "1";
    fail("Não foi possível abrir o jogo. Recarregue a página. Detalhe: " + message);
  };

  // Sem memória, o celular desliga o 3D e a imagem congela: avisa e oferece recarregar em vez de ficar parado.
  canvas.addEventListener("webglcontextlost", function (e) {
    e.preventDefault();
    $("estado").dataset.erro = "1";
    fail("O aparelho interrompeu o 3D por falta de memória. Feche outras abas e recarregue a página.");
    $("recarregar").hidden = false;
  });
  $("recarregar").addEventListener("click", function () { location.reload(); });

  var script = document.createElement("script");
  script.src = build.loader;
  script.onerror = function () { config.showBanner("arquivo do jogo não encontrado (" + build.loader + ")", "error"); };
  script.onload = function () {
    createUnityInstance(canvas, config, function (p) {
      $("nivel").style.width = Math.round(p * 100) + "%";
      $("barra").setAttribute("aria-valuenow", Math.round(p * 100));
      $("estado").textContent = p < 0.9 ? "Carregando " + Math.round(p * 100) + "%" : "Montando a pista";
    }).then(function (instance) { window.rallyInstance = instance; })
      .catch(function (e) { config.showBanner(String(e && e.message || e), "error"); });
  };
  document.body.appendChild(script);
})();
