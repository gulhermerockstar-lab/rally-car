// Funções do navegador chamadas pelo C# (Scripts/Jogo/WebBridge.cs).
mergeInto(LibraryManager.library, {
  RallyIsTouch: function () {
    return (navigator.maxTouchPoints > 0 && window.matchMedia("(pointer: coarse)").matches) ? 1 : 0;
  },
  // Ao começar a corrida, só no celular.
  RallyEnterRace: function () {
    if (window.rallyEnterRace) window.rallyEnterRace();
  },
  RallyToggleFullscreen: function () {
    if (window.rallyToggleFullscreen) window.rallyToggleFullscreen();
  },
  // 0 = não permitido, 1 = disponível, 2 = ligada, 3 = aberto pelo ícone da tela de início.
  RallyScreenMode: function () {
    return window.rallyScreenMode ? window.rallyScreenMode() : 0;
  },
  // Margem segura de um lado, como fração da tela. 0 = esquerda, 1 = direita, 2 = baixo, 3 = cima.
  RallyInset: function (side) {
    var probe = document.getElementById("rally-safe");
    if (!probe) return 0;
    var s = getComputedStyle(probe);
    var px = parseFloat([s.paddingLeft, s.paddingRight, s.paddingBottom, s.paddingTop][side]) || 0;
    return px / Math.max(1, side < 2 ? window.innerWidth : window.innerHeight);
  },
  RallyReady: function () {
    if (window.rallyReady) window.rallyReady();
  }
});
